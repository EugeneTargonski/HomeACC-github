namespace HomeACCBlazor.Models;

public class FinancialAdvice
{
    public string Summary { get; set; } = string.Empty;
    public List<string> KeyInsights { get; set; } = [];
    public List<string> Recommendations { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public SpendingAnalysis SpendingAnalysis { get; set; } = new();
    public DateTime AnalysisPeriodStart { get; set; }
    public DateTime AnalysisPeriodEnd { get; set; }
    public decimal TotalIncome { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal NetSavings { get; set; }
    public string Currency { get; set; } = "USD";
}

public class SpendingAnalysis
{
    public List<CategorySpending> TopCategories { get; set; } = [];
    public List<string> SpendingTrends { get; set; } = [];
}

public class CategorySpending
{
    public string CategoryName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal Percentage { get; set; }
}