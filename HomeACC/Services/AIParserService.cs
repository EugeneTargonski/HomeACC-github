using HomeACC.Configuration;
using HomeACC.Models;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;

namespace HomeACC.Services;

public class AIParserService : IAIParserService
{
    private readonly ChatClient? _chatClient;
    private readonly AzureOpenAISettings _settings;
    private readonly ILogger<AIParserService> _logger;

    // Token limits for very dense files
    private const int MAX_INPUT_TOKENS = 100000; // GPT-4o limit
    private const int CHARS_PER_TOKEN = 4;
    private const int MAX_INPUT_CHARS = MAX_INPUT_TOKENS * CHARS_PER_TOKEN; // ~400,000 chars
    
    // ULTRA aggressive chunking for extremely dense files (÷3 from previous)
    private const int CHUNK_SIZE_CHARS = 4444; // ~1,111 tokens per chunk (÷3)
    private const int MAX_LINES_PER_CHUNK = 33; // Maximum 33 lines per chunk (÷3)
    private const int REQUEST_TIMEOUT_SECONDS = 60; // 60 second timeout per chunk

    public AIParserService(
        IOptions<AzureOpenAISettings> settings,
        ILogger<AIParserService> logger)
    {
        _settings = settings.Value;
        _logger = logger;

        // Validate Azure OpenAI configuration
        if (string.IsNullOrEmpty(_settings.Endpoint))
        {
            _logger.LogError("Azure OpenAI Endpoint is not configured. Check Key Vault secret: AzureOpenAI-Endpoint");
            return;
        }

        if (string.IsNullOrEmpty(_settings.ApiKey))
        {
            _logger.LogError("Azure OpenAI ApiKey is not configured. Check Key Vault secret: AzureOpenAI-ApiKey");
            return;
        }

        if (string.IsNullOrEmpty(_settings.DeploymentName))
        {
            _logger.LogError("Azure OpenAI DeploymentName is not configured. Check Key Vault secret: AzureOpenAI-DeploymentName");
            return;
        }

        try
        {
            // Initialize ChatClient for Azure OpenAI
            _chatClient = new ChatClient(
                model: _settings.DeploymentName,
                credential: new ApiKeyCredential(_settings.ApiKey),
                options: new OpenAIClientOptions
                {
                    Endpoint = new Uri(_settings.Endpoint)
                });

            _logger.LogInformation("✅ Azure OpenAI ChatClient initialized successfully. Deployment: {Deployment}", _settings.DeploymentName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to initialize Azure OpenAI ChatClient. Endpoint: {Endpoint}, Deployment: {Deployment}",
                _settings.Endpoint, _settings.DeploymentName);
        }
    }

    public async Task<ImportResult> ParseTransactionsAsync(
        string fileContent,
        ImportFileType fileType,
        string? userInstructions = null,
        IProgress<(int current, int total, int transactionsFound)>? progress = null)
    {
        if (_chatClient == null)
        {
            var errorMessage = "Azure OpenAI is not configured. Please check application settings.";
            _logger.LogError(errorMessage);
            return new ImportResult
            {
                Errors = [errorMessage]
            };
        }

        try
        {
            var lines = fileContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var avgLineLength = fileContent.Length / Math.Max(lines.Length, 1);
            
            _logger.LogInformation("📄 File Analysis:");
            _logger.LogInformation("   - Total size: {Size:N0} characters ({SizeKB:N2} KB)", 
                fileContent.Length, fileContent.Length / 1024.0);
            _logger.LogInformation("   - Total lines: {Lines:N0} (excluding empty)", lines.Length);
            _logger.LogInformation("   - Avg line length: {AvgLength:N0} characters", avgLineLength);
            _logger.LogInformation("   - Estimated tokens: ~{Tokens:N0}", fileContent.Length / CHARS_PER_TOKEN);

            // Check if file exceeds absolute maximum
            if (fileContent.Length > MAX_INPUT_CHARS)
            {
                _logger.LogWarning("⚠️ File exceeds maximum size ({MaxSize:N0} chars). Current: {CurrentSize:N0} chars", 
                    MAX_INPUT_CHARS, fileContent.Length);
                return new ImportResult
                {
                    Errors = [$"File is too large ({fileContent.Length:N0} characters). Maximum supported: {MAX_INPUT_CHARS:N0} characters. Please split the file into smaller parts."]
                };
            }

            // ALWAYS use chunking for files > 100 lines to ensure reliability
            var needsChunking = lines.Length > MAX_LINES_PER_CHUNK;

            if (needsChunking)
            {
                _logger.LogInformation("📦 File requires chunking (size: {Size:N0} chars, lines: {Lines})", 
                    fileContent.Length, lines.Length);
                return await ParseLargeFileAsync(fileContent, fileType, userInstructions, progress);
            }

            // Normal single-request processing (only for very small files)
            _logger.LogInformation("✅ File is small enough for single-request processing");
            
            // Report progress: 0/1 chunks
            progress?.Report((0, 1, 0));
            
            var result = await ParseSingleChunkAsync(fileContent, fileType, userInstructions);
            
            // Report progress: 1/1 chunks
            progress?.Report((1, 1, result.Transactions.Count));
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error parsing transactions with AI");
            return new ImportResult
            {
                Errors = [$"AI parsing failed: {ex.Message}"]
            };
        }
    }

    private async Task<ImportResult> ParseSingleChunkAsync(
        string fileContent,
        ImportFileType fileType,
        string? userInstructions = null)
    {
        var systemPrompt = BuildSystemPrompt(fileType, userInstructions);

        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt),
            new UserChatMessage($"Parse this {fileType} content:\n\n{fileContent}")
        };

        var completionOptions = new ChatCompletionOptions
        {
            Temperature = 0.1f,
            MaxOutputTokenCount = 8000, // Reduced from 16000 for faster responses
            ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
        };

        _logger.LogInformation("📤 Sending request to Azure OpenAI (content: {Size:N0} chars)...", fileContent.Length);
        
        var startTime = DateTime.UtcNow;
        
        // Add timeout protection
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(REQUEST_TIMEOUT_SECONDS));
        var response = await _chatClient!.CompleteChatAsync(messages, completionOptions, cts.Token);
        
        var duration = DateTime.UtcNow - startTime;

        var jsonResult = response.Value.Content[0].Text;
        _logger.LogInformation("📥 Received response in {Duration:N1}s ({Length:N0} characters)", 
            duration.TotalSeconds, jsonResult.Length);

        var result = JsonSerializer.Deserialize<ImportResult>(jsonResult, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        });

        if (result == null)
        {
            _logger.LogError("❌ Failed to deserialize JSON response");
            return new ImportResult
            {
                Errors = ["Failed to parse AI response"],
                RawContent = jsonResult
            };
        }

        result.SuccessCount = result.Transactions.Count;
        _logger.LogInformation("✅ Successfully parsed {Count} transactions", result.SuccessCount);
        return result;
    }

    private async Task<ImportResult> ParseLargeFileAsync(
        string fileContent,
        ImportFileType fileType,
        string? userInstructions = null,
        IProgress<(int current, int total, int transactionsFound)>? progress = null)
    {
        var chunks = SplitIntoChunks(fileContent, fileType);
        var totalChunks = chunks.Count;
        
        _logger.LogInformation("📦 Split file into {ChunkCount} chunks (max {MaxLines} lines each)", 
            totalChunks, MAX_LINES_PER_CHUNK);

        // Report initial progress with actual chunk count
        progress?.Report((0, totalChunks, 0));

        var allTransactions = new List<ImportedTransaction>();
        var allErrors = new List<string>();
        var totalStartTime = DateTime.UtcNow;
        var successfulChunks = 0;
        var failedChunks = 0;

        for (int i = 0; i < chunks.Count; i++)
        {
            var chunkNumber = i + 1;
            var chunk = chunks[i];
            var chunkLines = chunk.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
            
            _logger.LogInformation("🔄 [{ChunkNum}/{Total}] Processing chunk ({Size:N0} chars, {Lines} lines)...", 
                chunkNumber, totalChunks, chunk.Length, chunkLines);

            try
            {
                var chunkStartTime = DateTime.UtcNow;
                var chunkResult = await ParseSingleChunkAsync(chunk, fileType, userInstructions);
                var chunkDuration = DateTime.UtcNow - chunkStartTime;
                
                if (chunkResult.Transactions.Any())
                {
                    allTransactions.AddRange(chunkResult.Transactions);
                    successfulChunks++;
                    _logger.LogInformation("   ✅ [{Duration:N1}s] Found {Count} transactions | Total: {Total}", 
                        chunkDuration.TotalSeconds, chunkResult.Transactions.Count, allTransactions.Count);
                }
                else
                {
                    _logger.LogWarning("   ⚠️ [{Duration:N1}s] No transactions found in this chunk", 
                        chunkDuration.TotalSeconds);
                }

                if (chunkResult.Errors.Any())
                {
                    allErrors.AddRange(chunkResult.Errors.Select(e => $"Chunk {chunkNumber}: {e}"));
                    _logger.LogWarning("   ⚠️ Chunk had {ErrorCount} errors", chunkResult.Errors.Count);
                }

                // Report progress after each chunk
                progress?.Report((chunkNumber, totalChunks, allTransactions.Count));
            }
            catch (OperationCanceledException)
            {
                failedChunks++;
                var error = $"Chunk {chunkNumber} timed out after {REQUEST_TIMEOUT_SECONDS} seconds";
                _logger.LogError("   ❌ {Error}", error);
                allErrors.Add(error);
                
                // Still report progress
                progress?.Report((chunkNumber, totalChunks, allTransactions.Count));
            }
            catch (Exception ex)
            {
                failedChunks++;
                var error = $"Chunk {chunkNumber} failed: {ex.Message}";
                _logger.LogError(ex, "   ❌ {Error}", error);
                allErrors.Add(error);
                
                // Still report progress
                progress?.Report((chunkNumber, totalChunks, allTransactions.Count));
            }

            // Rate limiting delay between chunks (except for last chunk)
            if (chunkNumber < chunks.Count)
            {
                _logger.LogInformation("   ⏳ Waiting 1 second before next chunk...");
                await Task.Delay(1000); // Reduced to 1 second for faster processing
            }

            // Progress update
            var percentComplete = (chunkNumber * 100.0 / totalChunks);
            _logger.LogInformation("📊 Progress: {Percent:N1}% complete ({Current}/{Total} chunks)", 
                percentComplete, chunkNumber, totalChunks);
        }

        var totalDuration = DateTime.UtcNow - totalStartTime;
        _logger.LogInformation("🎉 Completed in {Duration:N1}s!", totalDuration.TotalSeconds);
        _logger.LogInformation("   - Total transactions: {Total}", allTransactions.Count);
        _logger.LogInformation("   - Successful chunks: {Success}/{Total}", successfulChunks, totalChunks);
        _logger.LogInformation("   - Failed chunks: {Failed}/{Total}", failedChunks, totalChunks);

        if (allErrors.Any())
        {
            _logger.LogWarning("⚠️ Completed with {ErrorCount} errors/warnings", allErrors.Count);
        }

        return new ImportResult
        {
            Transactions = allTransactions,
            SuccessCount = allTransactions.Count,
            FailedCount = failedChunks,
            Errors = allErrors
        };
    }

    private List<string> SplitIntoChunks(string fileContent, ImportFileType fileType)
    {
        var chunks = new List<string>();

        if (fileType == ImportFileType.CSV || fileType == ImportFileType.TXT)
        {
            // Split by lines to preserve data integrity
            var lines = fileContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var currentChunk = new List<string>();
            var currentSize = 0;

            // Keep header line if CSV
            var headerLine = fileType == ImportFileType.CSV && lines.Length > 0 ? lines[0] : null;
            var startIndex = headerLine != null ? 1 : 0;

            _logger.LogInformation("   Chunking strategy: max {MaxChars:N0} chars OR {MaxLines} lines per chunk", 
                CHUNK_SIZE_CHARS, MAX_LINES_PER_CHUNK);

            for (int i = startIndex; i < lines.Length; i++)
            {
                var line = lines[i];
                var lineSize = line.Length + 1; // +1 for newline

                // Split if either size limit OR line count limit is reached
                if ((currentSize + lineSize > CHUNK_SIZE_CHARS || currentChunk.Count >= MAX_LINES_PER_CHUNK) 
                    && currentChunk.Any())
                {
                    // Create chunk with header if CSV
                    var chunkContent = headerLine != null 
                        ? headerLine + "\n" + string.Join("\n", currentChunk)
                        : string.Join("\n", currentChunk);
                    
                    chunks.Add(chunkContent);
                    _logger.LogInformation("      Chunk #{Number}: {Size:N0} chars, {Lines} data lines", 
                        chunks.Count, chunkContent.Length, currentChunk.Count);
                    
                    currentChunk.Clear();
                    currentSize = 0;
                }

                currentChunk.Add(line);
                currentSize += lineSize;
            }

            // Add remaining chunk
            if (currentChunk.Any())
            {
                var chunkContent = headerLine != null 
                    ? headerLine + "\n" + string.Join("\n", currentChunk)
                    : string.Join("\n", currentChunk);
                
                chunks.Add(chunkContent);
                _logger.LogInformation("      Final chunk #{Number}: {Size:N0} chars, {Lines} data lines", 
                    chunks.Count, chunkContent.Length, currentChunk.Count);
            }
        }
        else
        {
            // For PDFs, split by character count
            var position = 0;
            var chunkNumber = 1;
            
            while (position < fileContent.Length)
            {
                var length = Math.Min(CHUNK_SIZE_CHARS, fileContent.Length - position);
                chunks.Add(fileContent.Substring(position, length));
                _logger.LogInformation("      Chunk #{Number}: {Size:N0} chars", 
                    chunkNumber++, length);
                position += length;
            }
        }

        return chunks;
    }

    public async Task<string?> SuggestCategoryAsync(string description)
    {
        if (_chatClient == null)
        {
            _logger.LogWarning("Azure OpenAI is not configured. Cannot suggest category.");
            return null;
        }

        try
        {
            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(
                    "You are a financial categorization assistant. Suggest ONE category for the transaction. " +
                    "Common categories: Groceries, Dining, Transportation, Utilities, Entertainment, Shopping, " +
                    "Healthcare, Salary, Investment Income. Return only the category name."),
                new UserChatMessage($"Categorize: {description}")
            };

            var completionOptions = new ChatCompletionOptions
            {
                Temperature = 0.3f,
                MaxOutputTokenCount = 50
            };

            var response = await _chatClient.CompleteChatAsync(messages, completionOptions);

            return response.Value.Content[0].Text.Trim();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error suggesting category");
            return null;
        }
    }

    private static string BuildSystemPrompt(ImportFileType fileType, string? userInstructions)
    {
        var basePrompt = @"You are a financial transaction parser. Parse the following document and extract ALL transactions.

**CRITICAL REQUIREMENTS:**
1. Return ONLY valid JSON matching this exact schema (no markdown, no code blocks)
2. Date format: YYYY-MM-DD (convert from any format: DD.MM.YYYY, DD-MM-YYYY, etc.)
3. Amount: positive decimal number (no currency symbols, remove spaces and commas, convert comma to dot)
4. Type: 'Income' or 'Expense' (determine from context or amount sign)
5. Confidence: 0-100 (your confidence in the parsing)
6. IMPORTANT: Process EVERY row, do not skip or summarize

**CATEGORY NAMING RULES (CRITICAL):**
- Use SINGULAR form: 'Transport' not 'Transportation', 'Transfer' not 'Transfers'
- Use SHORT names: 'Health' not 'Health & Beauty', 'Sports' not 'Sports & Outdoors'
- Use SIMPLE names: 'Payment' not 'Online Payment' or 'Online Payments'
- Standard categories: Groceries, Dining, Transport, Utilities, Entertainment, Shopping, Health, Education, Salary, Investment, Insurance, Rent, Phone, Internet, Subscription, Gift, Charity, Travel, Pet, Sports, Transfer

**JSON Schema:**
{
  ""Transactions"": [
    {
      ""Date"": ""2026-01-15"",
      ""Amount"": 25.50,
      ""Description"": ""Starbucks Coffee"",
      ""CategorySuggestion"": ""Dining"",
      ""Type"": ""Expense"",
      ""Notes"": """",
      ""Confidence"": 95
    }
  ],
  ""SuccessCount"": 1,
  ""FailedCount"": 0,
  ""Errors"": []
}

**Parsing Guidelines:**
";

        var fileTypeInstructions = fileType switch
        {
            ImportFileType.CSV => @"- Parse EVERY CSV row (do not skip, do not summarize)
- Handle both comma and semicolon delimiters
- Skip only the header row
- Common column names: Date/Data, Description/Opis/Tytuł, Amount/Kwota, Balance/Saldo
- Amount may use comma as decimal separator: ""123,45"" → 123.45
- Ignore Balance/Saldo columns
- Date formats: auto-detect (YYYY-MM-DD, DD-MM-YYYY, DD.MM.YYYY)
- If amount is negative (with minus sign), it's an Expense; positive is Income",

            ImportFileType.PDF => @"- Extract from bank statement format
- Look for date, description, debit/credit columns
- Ignore headers, footers, page numbers
- Process all transaction rows",

            ImportFileType.TXT => @"- Parse plain text transactions
- Look for date patterns
- Identify amounts with currency symbols or decimal patterns
- Process all lines with transaction data",

            _ => ""
        };

        var finalPrompt = basePrompt + fileTypeInstructions;

        if (!string.IsNullOrEmpty(userInstructions))
        {
            finalPrompt += $"\n\n**Additional User Instructions:**\n{userInstructions}";
        }

        return finalPrompt;
    }
}