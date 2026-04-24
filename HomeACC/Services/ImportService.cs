using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace HomeACC.Services;

public class ImportService : IImportService
{
    private readonly HomeAccDbContext _db;
    private readonly IAIParserService _aiParser;
    private readonly ICategoryService _categoryService;
    private readonly ICategoryMatchingService _categoryMatching;
    private readonly ILogger<ImportService> _logger;
    private readonly IImportJobTracker _jobTracker;
    private readonly IServiceScopeFactory _scopeFactory;

    public ImportService(
        HomeAccDbContext db,
        IAIParserService aiParser,
        ICategoryService categoryService,
        ICategoryMatchingService categoryMatching,
        ILogger<ImportService> logger,
        IImportJobTracker jobTracker,
        IServiceScopeFactory scopeFactory)
    {
        _db = db;
        _aiParser = aiParser;
        _categoryService = categoryService;
        _categoryMatching = categoryMatching;
        _logger = logger;
        _jobTracker = jobTracker;
        _scopeFactory = scopeFactory;
    }

    public async Task<ImportResult> ImportTransactionsAsync(
        Stream fileStream,
        string fileName,
        int accountId,
        string? userInstructions = null)
    {
        try
        {
            // Determine file type
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var fileType = extension switch
            {
                ".pdf" => ImportFileType.PDF,
                ".csv" => ImportFileType.CSV,
                ".txt" => ImportFileType.TXT,
                _ => throw new ArgumentException($"Unsupported file type: {extension}")
            };

            // Read file content
            string fileContent;
            using (var reader = new StreamReader(fileStream, Encoding.UTF8))
            {
                fileContent = await reader.ReadToEndAsync();
            }

            if (string.IsNullOrWhiteSpace(fileContent))
            {
                return new ImportResult
                {
                    Errors = ["File is empty or could not be read"]
                };
            }

            _logger.LogInformation("Parsing {FileType} file: {FileName}, Size: {Size} bytes",
                fileType, fileName, fileContent.Length);

            // Parse with AI
            var result = await _aiParser.ParseTransactionsAsync(
                fileContent,
                fileType,
                userInstructions);

            // Analyze and flag new categories
            if (result.Transactions.Any())
            {
                await AnalyzeNewCategoriesAsync(result);
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing transactions from file: {FileName}", fileName);
            return new ImportResult
            {
                Errors = [$"Import failed: {ex.Message}"]
            };
        }
    }

    public string StartBackgroundImport(string fileContent, string fileName, int accountId, string? userInstructions = null)
    {
        var job = _jobTracker.CreateJob(accountId, fileName);
        
        Console.WriteLine($"🚀 BACKGROUND JOB STARTED: {job.Id} - File: {fileName}");
        _logger.LogInformation("🚀 Started background import job {JobId} for file {FileName}", 
            job.Id, fileName);

        // Fire-and-forget with comprehensive exception logging
        _ = Task.Run(async () => 
        {
            try
            {
                Console.WriteLine($"🎬 Task.Run STARTED for job {job.Id}");
                _logger.LogInformation("🎬 Task.Run STARTED for job {JobId}", job.Id);
                
                await ProcessImportJobAsync(job.Id, fileContent, fileName, accountId, userInstructions);
                
                Console.WriteLine($"✅ Task.Run COMPLETED for job {job.Id}");
                _logger.LogInformation("✅ Task.Run COMPLETED for job {JobId}", job.Id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 UNHANDLED EXCEPTION in Task.Run for job {job.Id}");
                Console.WriteLine($"💥 Exception Type: {ex.GetType().Name}");
                Console.WriteLine($"💥 Message: {ex.Message}");
                Console.WriteLine($"💥 StackTrace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"💥 Inner Exception: {ex.InnerException.Message}");
                    Console.WriteLine($"💥 Inner StackTrace: {ex.InnerException.StackTrace}");
                }
                
                _logger.LogCritical(ex, "💥 UNHANDLED EXCEPTION in Task.Run for job {JobId}", job.Id);
                
                // Make sure job is marked as failed
                try
                {
                    _jobTracker.FailJob(job.Id, $"Unhandled exception: {ex.Message}");
                }
                catch (Exception trackerEx)
                {
                    Console.WriteLine($"❌ Failed to update job tracker: {trackerEx.Message}");
                    _logger.LogError(trackerEx, "❌ Failed to update job tracker for job {JobId}", job.Id);
                }
            }
        });

        Console.WriteLine($"📤 Returning JobId: {job.Id}");
        _logger.LogInformation("📤 Returning JobId: {JobId}", job.Id);
        return job.Id;
    }

    public ImportJob? GetImportJobStatus(string jobId)
    {
        return _jobTracker.GetJob(jobId);
    }

    private async Task ProcessImportJobAsync(string jobId, string fileContent, string fileName, int accountId, string? userInstructions)
    {
        // Create a new scope for all database operations
        using var scope = _scopeFactory.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<ImportService>>();
        var jobTracker = scope.ServiceProvider.GetRequiredService<IImportJobTracker>();
        
        try
        {
            logger.LogInformation("📦 Job {JobId}: Starting AI parsing...", jobId);
            Console.WriteLine($"📦 Job {jobId}: Starting AI parsing...");
            
            // Update status immediately
            var job = jobTracker.GetJob(jobId);
            if (job != null)
            {
                job.Status = ImportJobStatus.Processing;
                logger.LogInformation("📊 Job {JobId}: Status set to Processing", jobId);
            }
            else
            {
                logger.LogError("❌ Job {JobId}: Job not found in tracker!", jobId);
                return;
            }

            // Determine file type
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var fileType = extension switch
            {
                ".pdf" => ImportFileType.PDF,
                ".csv" => ImportFileType.CSV,
                ".txt" => ImportFileType.TXT,
                _ => throw new ArgumentException($"Unsupported file type: {extension}")
            };

            logger.LogInformation("📄 Job {JobId}: File type determined as {FileType}", jobId, fileType);

            // Parse with AI using progress callback
            logger.LogInformation("🚀 Job {JobId}: Calling AI parser with progress tracking...", jobId);
            
            var aiParserService = scope.ServiceProvider.GetRequiredService<IAIParserService>();
            
            // Create progress reporter that updates the job tracker
            var progress = new Progress<(int current, int total, int transactionsFound)>(update =>
            {
                var (current, total, transactionsFound) = update;
                
                // Update job with actual chunk counts from AI parser
                var currentJob = jobTracker.GetJob(jobId);
                if (currentJob != null)
                {
                    currentJob.TotalChunks = total;
                    jobTracker.UpdateProgress(jobId, current, transactionsFound);
                    
                    logger.LogInformation("📊 Job {JobId}: Progress {Current}/{Total} chunks, {Trans} transactions", 
                        jobId, current, total, transactionsFound);
                    Console.WriteLine($"📊 Job {jobId}: Progress {current}/{total} chunks, {transactionsFound} transactions");
                }
            });
            
            var result = await aiParserService.ParseTransactionsAsync(fileContent, fileType, userInstructions, progress);
            
            logger.LogInformation("✅ Job {JobId}: AI parser completed with {Count} transactions", 
                jobId, result.Transactions.Count);

            // Analyze new categories
            if (result.Transactions.Any())
            {
                logger.LogInformation("🔍 Job {JobId}: Analyzing categories...", jobId);
                var dbContext = scope.ServiceProvider.GetRequiredService<HomeAccDbContext>();
                
                var existingCategories = await dbContext.Categories
                    .Where(c => c.IsActive)
                    .Select(c => c.Name)
                    .ToListAsync();

                var suggestedCategories = result.Transactions
                    .Where(t => !string.IsNullOrEmpty(t.CategorySuggestion))
                    .Select(t => t.CategorySuggestion!)
                    .Distinct()
                    .ToList();

                var newCategories = suggestedCategories
                    .Where(suggested => !existingCategories.Contains(suggested, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                if (newCategories.Any())
                {
                    var message = $"ℹ️ New categories will be created: {string.Join(", ", newCategories)}";
                    result.Errors.Add(message);
                    logger.LogInformation("📊 Job {JobId}: {Message}", jobId, message);
                }
            }

            // Complete job
            jobTracker.CompleteJob(jobId, result);

            logger.LogInformation("✅ Job {JobId}: Completed successfully with {Count} transactions", 
                jobId, result.Transactions.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Job {JobId}: Failed with exception: {Message}", jobId, ex.Message);
            logger.LogError("❌ Job {JobId}: Stack trace: {StackTrace}", jobId, ex.StackTrace);
            Console.WriteLine($"❌ Job {jobId}: Exception - {ex.Message}");
            Console.WriteLine($"❌ Stack: {ex.StackTrace}");
            jobTracker.FailJob(jobId, ex.Message);
        }
    }

    private async Task AnalyzeNewCategoriesAsync(ImportResult result)
    {
        var existingCategories = await _db.Categories
            .Where(c => c.IsActive)
            .Select(c => c.Name)
            .ToListAsync();

        var suggestedCategories = result.Transactions
            .Where(t => !string.IsNullOrEmpty(t.CategorySuggestion))
            .Select(t => t.CategorySuggestion!)
            .Distinct()
            .ToList();

        var newCategories = suggestedCategories
            .Where(suggested => !existingCategories.Contains(suggested, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (newCategories.Any())
        {
            var message = $"ℹ️ New categories will be created: {string.Join(", ", newCategories)}";
            result.Errors.Add(message);
            _logger.LogInformation(message);
        }
    }

    public async Task<int> SaveImportedTransactionsAsync(
        List<ImportedTransaction> transactions,
        int accountId,
        string userId)
    {
        var savedCount = 0;
        var errors = new List<string>();
        var createdCategories = new HashSet<string>();

        _logger.LogInformation("Starting to save {Count} imported transactions for account {AccountId}", 
            transactions.Count, accountId);

        // Load all existing categories once
        var existingCategories = await _db.Categories
            .Where(c => c.IsActive)
            .ToListAsync();

        foreach (var importedTx in transactions)
        {
            try
            {
                // Find or create category
                int? categoryId = null;
                if (!string.IsNullOrEmpty(importedTx.CategorySuggestion))
                {
                    // First, try to find similar existing category
                    var similarCategory = await _categoryMatching.FindSimilarCategoryAsync(
                        importedTx.CategorySuggestion, 
                        existingCategories);

                    if (similarCategory != null)
                    {
                        categoryId = similarCategory.Id;
                        _logger.LogInformation("📎 Matched '{Suggested}' to existing category '{Existing}' (ID: {Id})", 
                            importedTx.CategorySuggestion, similarCategory.Name, similarCategory.Id);
                    }
                    else
                    {
                        // Normalize the name before creating
                        var normalizedName = _categoryMatching.NormalizeCategoryName(importedTx.CategorySuggestion);
                        
                        // Double-check with normalized name
                        var exactMatch = existingCategories.FirstOrDefault(c => 
                            c.Name.Equals(normalizedName, StringComparison.OrdinalIgnoreCase));
                        
                        if (exactMatch != null)
                        {
                            categoryId = exactMatch.Id;
                            _logger.LogInformation("📎 Exact match found for normalized '{Normalized}' → '{Existing}' (ID: {Id})", 
                                normalizedName, exactMatch.Name, exactMatch.Id);
                        }
                        else
                        {
                            // Create new category with normalized name
                            var categoryType = importedTx.Type switch
                            {
                                TransactionType.Income => CategoryType.Income,
                                TransactionType.Expense => CategoryType.Expense,
                                TransactionType.Transfer => CategoryType.Expense,
                                _ => CategoryType.Expense
                            };

                            var newCategory = new Category
                            {
                                Name = normalizedName,
                                Type = categoryType,
                                Icon = GetDefaultIcon(normalizedName),
                                Color = GetCategoryColor(normalizedName),
                                IsActive = true
                            };
                            
                            _db.Categories.Add(newCategory);
                            await _db.SaveChangesAsync();
                            
                            existingCategories.Add(newCategory);
                            createdCategories.Add(newCategory.Name);
                            categoryId = newCategory.Id;
                            
                            _logger.LogInformation("✨ Created new category: '{Name}' (normalized from '{Original}', ID: {Id}, Type: {Type}, Icon: {Icon})", 
                                newCategory.Name, importedTx.CategorySuggestion, newCategory.Id, newCategory.Type, newCategory.Icon);
                        }
                    }
                }
                else
                {
                    // Use or create "Uncategorized" category
                    var uncategorizedCategory = existingCategories.FirstOrDefault(c => 
                        c.Name == "Uncategorized");

                    if (uncategorizedCategory == null)
                    {
                        uncategorizedCategory = new Category
                        {
                            Name = "Uncategorized",
                            Type = CategoryType.Expense,
                            Icon = "❓",
                            Color = "#6c757d",
                            IsActive = true
                        };
                        
                        _db.Categories.Add(uncategorizedCategory);
                        await _db.SaveChangesAsync();
                        
                        existingCategories.Add(uncategorizedCategory);
                        createdCategories.Add("Uncategorized");
                        _logger.LogInformation("Created 'Uncategorized' category (ID: {CategoryId})", 
                            uncategorizedCategory.Id);
                    }

                    categoryId = uncategorizedCategory.Id;
                }

                if (!categoryId.HasValue || categoryId.Value <= 0)
                {
                    var error = $"Invalid category for transaction: {importedTx.Description}";
                    _logger.LogError(error);
                    errors.Add(error);
                    continue;
                }

                // Create transaction
                var transaction = new Transaction
                {
                    AccountId = accountId,
                    CategoryId = categoryId.Value,
                    Type = importedTx.Type,
                    Amount = importedTx.Amount,
                    Date = importedTx.Date,
                    Description = importedTx.Description,
                    Notes = importedTx.Notes
                };

                _db.Transactions.Add(transaction);
                savedCount++;
            }
            catch (Exception ex)
            {
                var error = $"Failed to save transaction '{importedTx.Description}': {ex.Message}";
                _logger.LogError(ex, error);
                errors.Add(error);
            }
        }

        try
        {
            await _db.SaveChangesAsync();
            
            if (createdCategories.Any())
            {
                _logger.LogInformation("✅ Successfully saved {SavedCount} transactions and created {CategoryCount} new categories: {Categories}", 
                    savedCount, createdCategories.Count, string.Join(", ", createdCategories));
            }
            else
            {
                _logger.LogInformation("✅ Successfully saved {SavedCount} transactions", savedCount);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to save transactions to database");
            throw new Exception($"Database save failed: {ex.Message}. Errors: {string.Join(", ", errors)}");
        }

        if (errors.Any())
        {
            _logger.LogWarning("Completed with {ErrorCount} errors: {Errors}", 
                errors.Count, string.Join("; ", errors));
        }

        return savedCount;
    }

    private static string GetDefaultIcon(string categoryName)
    {
        return categoryName.ToLowerInvariant() switch
        {
            var c when c.Contains("grocery") || c.Contains("groceries") || c.Contains("food") => "🛒",
            var c when c.Contains("dining") || c.Contains("restaurant") => "🍽️",
            var c when c.Contains("transport") || c.Contains("gas") || c.Contains("automotive") || c.Contains("car") => "🚗",
            var c when c.Contains("utility") || c.Contains("utilities") || c.Contains("electric") || c.Contains("water") => "💡",
            var c when c.Contains("entertainment") || c.Contains("movie") => "🎬",
            var c when c.Contains("shopping") || c.Contains("clothes") || c.Contains("online shopping") => "🛍️",
            var c when c.Contains("health") || c.Contains("medical") => "🏥",
            var c when c.Contains("education") || c.Contains("school") => "📚",
            var c when c.Contains("salary") || c.Contains("income") => "💰",
            var c when c.Contains("investment") => "📈",
            var c when c.Contains("insurance") => "🛡️",
            var c when c.Contains("rent") || c.Contains("mortgage") => "🏠",
            var c when c.Contains("phone") || c.Contains("mobile") => "📱",
            var c when c.Contains("internet") => "🌐",
            var c when c.Contains("subscription") => "📺",
            var c when c.Contains("gift") => "🎁",
            var c when c.Contains("charity") || c.Contains("donation") => "❤️",
            var c when c.Contains("travel") || c.Contains("vacation") => "✈️",
            var c when c.Contains("pet") => "🐾",
            var c when c.Contains("sport") || c.Contains("gym") || c.Contains("fitness") => "💪",
            _ => "📁"
        };
    }

    private static string GetCategoryColor(string categoryName)
    {
        return categoryName.ToLowerInvariant() switch
        {
            var c when c.Contains("grocery") || c.Contains("groceries") => "#28a745",
            var c when c.Contains("dining") || c.Contains("restaurant") => "#fd7e14",
            var c when c.Contains("transport") || c.Contains("automotive") => "#007bff",
            var c when c.Contains("utility") || c.Contains("utilities") => "#ffc107",
            var c when c.Contains("entertainment") => "#e83e8c",
            var c when c.Contains("shopping") => "#6f42c1",
            var c when c.Contains("health") || c.Contains("medical") => "#dc3545",
            var c when c.Contains("education") => "#17a2b8",
            var c when c.Contains("salary") || c.Contains("income") => "#20c997",
            var c when c.Contains("investment") => "#00d4aa",
            var c when c.Contains("insurance") => "#6610f2",
            var c when c.Contains("rent") || c.Contains("mortgage") => "#795548",
            _ => "#667eea"
        };
    }
}