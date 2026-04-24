namespace HomeACC.Services;

public interface IReportService
{
    Task<FinancialSummary> GetFinancialSummaryAsync(DateTime? startDate, DateTime? endDate);
    Task<IEnumerable<MonthlyTrend>> GetTrendsAsync(int months = 6);
}

public record FinancialSummary(
    DatePeriod Period,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal NetSavings,
    IEnumerable<CategoryExpense> ExpensesByCategory
);

public record DatePeriod(DateTime Start, DateTime End);

public record CategoryExpense(string Category, decimal Total);

public record MonthlyTrend(int Year, int Month, string Type, decimal Total);