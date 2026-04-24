using HomeACC.Configuration;
using HomeACC.Data;
using HomeACC.DTOs;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text;
using System.Text.Json;

namespace HomeACC.Services;

public class AIConsultantService : IAIConsultantService
{
    private readonly HomeAccDbContext _db;
    private readonly ChatClient? _chatClient;
    private readonly ILogger<AIConsultantService> _logger;

    public AIConsultantService(
        HomeAccDbContext db,
        IOptions<AzureOpenAISettings> settings,
        ILogger<AIConsultantService> logger)
    {
        _db = db;
        _logger = logger;

        var azureSettings = settings.Value;

        if (string.IsNullOrEmpty(azureSettings.Endpoint) ||
            string.IsNullOrEmpty(azureSettings.ApiKey) ||
            string.IsNullOrEmpty(azureSettings.DeploymentName))
        {
            _logger.LogError("Azure OpenAI is not properly configured for AI Consultant");
            return;
        }

        try
        {
            _chatClient = new ChatClient(
                model: azureSettings.DeploymentName,
                credential: new ApiKeyCredential(azureSettings.ApiKey),
                options: new OpenAIClientOptions
                {
                    Endpoint = new Uri(azureSettings.Endpoint)
                });

            _logger.LogInformation("✅ AI Consultant initialized successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Failed to initialize AI Consultant");
        }
    }

    public async Task<FinancialAdvice> GetFinancialAdviceAsync(
        DateTime startDate,
        DateTime endDate,
        int? accountId = null,
        string? specificQuestion = null)
    {
        if (_chatClient == null)
        {
            return new FinancialAdvice
            {
                Summary = "AI Consultant is not available. Please check configuration.",
                Warnings = ["Azure OpenAI configuration is missing or invalid"]
            };
        }

        try
        {
            _logger.LogInformation("🤖 Analyzing transactions from {Start} to {End}", 
                startDate.ToString("yyyy-MM-dd"), endDate.ToString("yyyy-MM-dd"));

            // Fetch transactions for the period
            var query = _db.Transactions
                .Include(t => t.Category)
                .Include(t => t.Account)
                .Where(t => t.Date >= startDate && t.Date <= endDate);

            if (accountId.HasValue)
            {
                query = query.Where(t => t.AccountId == accountId.Value);
            }

            var transactions = await query
                .OrderByDescending(t => t.Date)
                .ToListAsync();

            if (!transactions.Any())
            {
                return new FinancialAdvice
                {
                    Summary = "No transactions found for the specified period.",
                    AnalysisPeriodStart = startDate,
                    AnalysisPeriodEnd = endDate
                };
            }

            // Determine currency from transactions
            var currency = transactions.FirstOrDefault()?.Account?.Currency ?? "USD";

            // Identify savings transfers based on Notes field
            var savingsTransferKeywords = new[] 
            { 
                "saving", "transfer to saving", "moved to saving", "savings account",
                "emergency fund", "investment", "401k", "ira", "pension"
            };

            var savingsTransfers = transactions
                .Where(t => t.Type == TransactionType.Expense && 
                           !string.IsNullOrWhiteSpace(t.Notes) &&
                           savingsTransferKeywords.Any(keyword => 
                               t.Notes.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            var totalSavingsTransfers = savingsTransfers.Sum(t => t.Amount);

            // Calculate basic metrics
            var totalIncome = transactions
                .Where(t => t.Type == TransactionType.Income)
                .Sum(t => t.Amount);

            // Total expenses EXCLUDING savings transfers
            var actualExpenses = transactions
                .Where(t => t.Type == TransactionType.Expense && !savingsTransfers.Contains(t))
                .Sum(t => t.Amount);

            // Net savings = Income - Actual Expenses (transfers are already savings, not expenses)
            var netSavings = totalIncome - actualExpenses;

            // Category breakdown (excluding savings transfers)
            var categoryBreakdown = transactions
                .Where(t => t.Type == TransactionType.Expense && !savingsTransfers.Contains(t))
                .GroupBy(t => t.Category?.Name ?? "Uncategorized")
                .Select(g => new CategorySpending
                {
                    CategoryName = g.Key,
                    Amount = g.Sum(t => t.Amount),
                    Percentage = actualExpenses > 0 ? (g.Sum(t => t.Amount) / actualExpenses * 100) : 0
                })
                .OrderByDescending(c => c.Amount)
                .Take(10)
                .ToList();

            // Build financial data summary for AI
            var financialDataSummary = BuildFinancialDataSummary(
                transactions, 
                totalIncome, 
                actualExpenses,
                netSavings, 
                categoryBreakdown, 
                startDate, 
                endDate,
                currency,
                totalSavingsTransfers,
                savingsTransfers.Count);

            // Get AI analysis
            var aiResponse = await GetAIAnalysisAsync(financialDataSummary, specificQuestion);

            // Parse AI response and combine with calculated data
            var advice = ParseAIResponse(aiResponse, startDate, endDate, totalIncome, actualExpenses, netSavings, categoryBreakdown);
            advice.Currency = currency;

            return advice;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error getting financial advice");
            return new FinancialAdvice
            {
                Summary = "An error occurred while analyzing your finances.",
                Warnings = [$"Error: {ex.Message}"],
                AnalysisPeriodStart = startDate,
                AnalysisPeriodEnd = endDate
            };
        }
    }

    private string BuildFinancialDataSummary(
        List<Transaction> transactions,
        decimal totalIncome,
        decimal actualExpenses,
        decimal netSavings,
        List<CategorySpending> categoryBreakdown,
        DateTime startDate,
        DateTime endDate,
        string currency,
        decimal totalSavingsTransfers,
        int savingsTransfersCount)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Period: {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");
        sb.AppendLine($"Currency: {currency}");
        sb.AppendLine($"Total Transactions: {transactions.Count}");
        sb.AppendLine($"Total Income: {totalIncome:N2} {currency}");
        sb.AppendLine($"Actual Expenses (excluding transfers): {actualExpenses:N2} {currency}");
        sb.AppendLine($"Savings Transfers: {totalSavingsTransfers:N2} {currency} ({savingsTransfersCount} transactions)");
        sb.AppendLine($"Net Savings: {netSavings:N2} {currency}");
        sb.AppendLine($"Savings Rate: {(totalIncome > 0 ? (netSavings / totalIncome * 100) : 0):N2}%");
        sb.AppendLine();
        sb.AppendLine("IMPORTANT: Expenses shown above EXCLUDE transfers to savings accounts.");
        sb.AppendLine($"The user transferred {totalSavingsTransfers:N2} {currency} to savings (identified from Notes field).");
        sb.AppendLine("These transfers are NOT counted as expenses - they are savings!");
        sb.AppendLine();

        sb.AppendLine("Top Spending Categories (excluding savings transfers):");
        foreach (var category in categoryBreakdown)
        {
            sb.AppendLine($"  - {category.CategoryName}: {category.Amount:N2} {currency} ({category.Percentage:N1}%)");
        }
        sb.AppendLine();

        // Include ALL raw transactions for detailed analysis
        sb.AppendLine($"All Transactions ({transactions.Count} total):");
        sb.AppendLine("Format: Date | Type | Category | Amount | Description | Account | Notes");
        foreach (var tx in transactions)
        {
            var notes = !string.IsNullOrWhiteSpace(tx.Notes) ? tx.Notes : "N/A";
            sb.AppendLine($"  {tx.Date:yyyy-MM-dd} | {tx.Type} | {tx.Category?.Name ?? "Unknown"} | {tx.Amount:N2} {currency} | {tx.Description ?? "N/A"} | {tx.Account?.Name ?? "Unknown"} | {notes}");
        }

        return sb.ToString();
    }

    private async Task<string> GetAIAnalysisAsync(string financialData, string? specificQuestion)
    {
        var systemPrompt = @"You are an expert financial advisor providing personalized financial advice based on complete transaction data.

**Your Role:**
- Analyze ALL transactions in detail to identify spending patterns and financial health
- Provide actionable, specific recommendations based on the complete transaction history
- Identify potential issues, opportunities, and spending anomalies
- Be encouraging but honest
- Focus on practical, achievable goals
- **IMPORTANT: Use the currency code provided in the data (e.g., PLN, USD, EUR) in your responses, NOT dollar signs**

**Data Provided:**
You receive the COMPLETE raw transaction list for the period, not just a sample. Each transaction includes:
- Date, Type (Income/Expense), Category, Amount, Description, Account, and Notes

**CRITICAL - Understanding the Financial Metrics:**
The expense and savings calculations ALREADY ACCOUNT for savings transfers identified in the Notes field:
- Actual Expenses = Real spending EXCLUDING transfers to savings
- Savings Transfers = Money moved to savings accounts (identified from Notes)
- Net Savings = Income minus Actual Expenses (already reflects true savings behavior)
- Savings Rate = Already calculated correctly including savings transfers

**Analyzing Notes Field:**
The Notes field contains important context:
- **Transfers to savings accounts** - Keywords like 'saving', 'transfer', 'moved to savings'
- **Investment contributions** - Keywords like 'investment', '401k', 'IRA', 'pension'
- **Debt payments** - Keywords like 'loan payment', 'mortgage', 'credit card payment'
- **Refunds or returns** - Keywords like 'refund', 'return', 'reimbursement'
- **Split transactions** - Notes explaining categorization
- **Context for unusual amounts** - Explanations for large transactions

**IMPORTANT:** Savings transfers have ALREADY been excluded from expenses. Do not treat them as regular expenses!

Use the transaction data to:
- Identify recurring expenses and their frequency
- Spot unusual or one-time large transactions
- Detect spending patterns by merchant/description
- Analyze day-of-week or time-based spending habits
- Find potential subscription services or recurring charges
- Identify opportunities for cost reduction

**Response Format (JSON):**
{
  ""summary"": ""Brief 2-3 sentence overview of financial health based on ALL transactions"",
  ""keyInsights"": [""Insight 1"", ""Insight 2"", ""Insight 3""],
  ""recommendations"": [""Action 1"", ""Action 2"", ""Action 3""],
  ""warnings"": [""Warning 1 if any""],
  ""spendingTrends"": [""Trend 1"", ""Trend 2""]
}

**Guidelines:**
- Analyze the COMPLETE transaction dataset, not just summaries
- **PAY ATTENTION to the financial summary** - expenses already exclude savings transfers
- Keep insights clear and specific, referencing actual transactions when relevant
- Make recommendations actionable (not generic)
- Include warnings only if there are concerning patterns
- Identify both positive and negative trends
- Consider the time period when making assessments
- **Always reference amounts using the actual currency from the data (PLN, USD, EUR, etc.)**
- Look for recurring patterns, unusual transactions, and optimization opportunities
- **Acknowledge the savings transfers shown in the summary**";

        var userMessage = specificQuestion != null
            ? $"**Financial Data:**\n{financialData}\n\n**Specific Question:**\n{specificQuestion}"
            : $"**Financial Data:**\n{financialData}\n\nProvide comprehensive financial advice.";

        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userMessage)
        };

        var completionOptions = new ChatCompletionOptions
        {
            Temperature = 0.7f,
            MaxOutputTokenCount = 2000,
            ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
        };

        _logger.LogInformation("📤 Sending analysis request to AI...");
        var startTime = DateTime.UtcNow;

        var response = await _chatClient!.CompleteChatAsync(messages, completionOptions);
        var duration = DateTime.UtcNow - startTime;

        var jsonResult = response.Value.Content[0].Text;
        _logger.LogInformation("📥 Received AI analysis in {Duration:N1}s", duration.TotalSeconds);

        return jsonResult;
    }

    private FinancialAdvice ParseAIResponse(
        string aiResponse,
        DateTime startDate,
        DateTime endDate,
        decimal totalIncome,
        decimal totalExpenses,
        decimal netSavings,
        List<CategorySpending> categoryBreakdown)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var aiData = JsonSerializer.Deserialize<AIResponseData>(aiResponse, options);

            return new FinancialAdvice
            {
                Summary = aiData?.Summary ?? "Analysis complete.",
                KeyInsights = aiData?.KeyInsights ?? [],
                Recommendations = aiData?.Recommendations ?? [],
                Warnings = aiData?.Warnings ?? [],
                SpendingAnalysis = new SpendingAnalysis
                {
                    TopCategories = categoryBreakdown,
                    SpendingTrends = aiData?.SpendingTrends ?? []
                },
                AnalysisPeriodStart = startDate,
                AnalysisPeriodEnd = endDate,
                TotalIncome = totalIncome,
                TotalExpenses = totalExpenses,
                NetSavings = netSavings
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse AI response, using raw content");
            
            return new FinancialAdvice
            {
                Summary = "Analysis completed with limited formatting.",
                KeyInsights = ["Unable to parse detailed insights"],
                Recommendations = [],
                Warnings = [],
                SpendingAnalysis = new SpendingAnalysis
                {
                    TopCategories = categoryBreakdown,
                    SpendingTrends = []
                },
                AnalysisPeriodStart = startDate,
                AnalysisPeriodEnd = endDate,
                TotalIncome = totalIncome,
                TotalExpenses = totalExpenses,
                NetSavings = netSavings
            };
        }
    }

    private class AIResponseData
    {
        public string Summary { get; set; } = string.Empty;
        public List<string> KeyInsights { get; set; } = [];
        public List<string> Recommendations { get; set; } = [];
        public List<string> Warnings { get; set; } = [];
        public List<string> SpendingTrends { get; set; } = [];
    }

    public async IAsyncEnumerable<string> StreamChatResponseAsync(
        DateTime startDate,
        DateTime endDate,
        int? accountId,
        List<ChatMessageDto> conversationHistory,
        string userMessage)
    {
        if (_chatClient == null)
        {
            yield return "AI Consultant is not available. Please check configuration.";
            yield break;
        }

        // Fetch financial data for context
        var query = _db.Transactions
            .Include(t => t.Category)
            .Include(t => t.Account)
            .Where(t => t.Date >= startDate && t.Date <= endDate);

        if (accountId.HasValue)
        {
            query = query.Where(t => t.AccountId == accountId.Value);
        }

        var transactions = await query
            .OrderByDescending(t => t.Date)
            .ToListAsync();

        var currency = transactions.FirstOrDefault()?.Account?.Currency ?? "USD";

        // Identify savings transfers based on Notes field
        var savingsTransferKeywords = new[] 
        { 
            "saving", "transfer to saving", "moved to saving", "savings account",
            "emergency fund", "investment", "401k", "ira", "pension"
        };

        var savingsTransfers = transactions
            .Where(t => t.Type == TransactionType.Expense && 
                       !string.IsNullOrWhiteSpace(t.Notes) &&
                       savingsTransferKeywords.Any(keyword => 
                           t.Notes.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var totalSavingsTransfers = savingsTransfers.Sum(t => t.Amount);

        var totalIncome = transactions
            .Where(t => t.Type == TransactionType.Income)
            .Sum(t => t.Amount);

        // Actual expenses EXCLUDING savings transfers
        var actualExpenses = transactions
            .Where(t => t.Type == TransactionType.Expense && !savingsTransfers.Contains(t))
            .Sum(t => t.Amount);

        var netSavings = totalIncome - actualExpenses;

        var categoryBreakdown = transactions
            .Where(t => t.Type == TransactionType.Expense && !savingsTransfers.Contains(t))
            .GroupBy(t => t.Category?.Name ?? "Uncategorized")
            .Select(g => new CategorySpending
            {
                CategoryName = g.Key,
                Amount = g.Sum(t => t.Amount),
                Percentage = actualExpenses > 0 ? (g.Sum(t => t.Amount) / actualExpenses * 100) : 0
            })
            .OrderByDescending(c => c.Amount)
            .Take(10)
            .ToList();

        var financialDataSummary = BuildFinancialDataSummary(
            transactions,
            totalIncome,
            actualExpenses,
            netSavings,
            categoryBreakdown,
            startDate,
            endDate,
            currency,
            totalSavingsTransfers,
            savingsTransfers.Count);

        // Build chat messages
        var messages = new List<ChatMessage>();

        var systemPrompt = @$"You are an expert financial advisor with access to the user's financial data. 
You provide personalized, conversational financial advice.

**Financial Context:**
{financialDataSummary}

**IMPORTANT - Transaction Data Format:**
Each transaction includes: Date | Type | Category | Amount | Description | Account | Notes

**CRITICAL - Analyzing Notes Field:**
The Notes field contains important context that you MUST consider in your responses:
- **Transfers to savings** - Look for 'saving', 'transfer', 'moved to savings' - these are NOT expenses!
- **Investment contributions** - Keywords like 'investment', '401k', 'IRA', 'pension'
- **Debt payments** - 'loan payment', 'mortgage', 'credit card payment'
- **Refunds** - 'refund', 'return', 'reimbursement'
- **Additional context** - User explanations for transactions

When users ask about spending or savings, make sure to check the Notes field to give accurate answers.

**Your Role:**
- Answer questions about spending, income, and savings patterns
- Provide actionable, specific recommendations
- Be conversational and friendly but professional
- Reference specific data from the context when relevant
- **Check the Notes field** before categorizing transactions as expenses
- **IMPORTANT: Use the currency code ({currency}) in your responses, NOT dollar signs**

**Guidelines:**
- Keep responses concise and clear
- Ask clarifying questions when needed
- Be encouraging and supportive
- Focus on actionable advice
- **Always read the Notes field** to understand transaction context";

        messages.Add(new SystemChatMessage(systemPrompt));

        // Add conversation history
        foreach (var historyMsg in conversationHistory)
        {
            if (historyMsg.Role == "user")
            {
                messages.Add(new UserChatMessage(historyMsg.Content));
            }
            else if (historyMsg.Role == "assistant")
            {
                messages.Add(new AssistantChatMessage(historyMsg.Content));
            }
        }

        // Add current user message
        messages.Add(new UserChatMessage(userMessage));

        var completionOptions = new ChatCompletionOptions
        {
            Temperature = 0.7f,
            MaxOutputTokenCount = 1000
        };

        _logger.LogInformation("📤 Streaming chat response for: {Message}", userMessage.Substring(0, Math.Min(50, userMessage.Length)));

        await foreach (var update in _chatClient.CompleteChatStreamingAsync(messages, completionOptions))
        {
            foreach (var contentPart in update.ContentUpdate)
            {
                if (!string.IsNullOrEmpty(contentPart.Text))
                {
                    yield return contentPart.Text;
                }
            }
        }
    }
}