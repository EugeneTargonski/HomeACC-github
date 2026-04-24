using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Services;

public class ReportService : IReportService
{
    private readonly HomeAccDbContext _db;

    public ReportService(HomeAccDbContext db)
    {
        _db = db;
    }

    public async Task<FinancialSummary> GetFinancialSummaryAsync(DateTime? startDate, DateTime? endDate)
    {
        var start = startDate ?? DateTime.UtcNow.AddMonths(-1);
        var end = endDate ?? DateTime.UtcNow;

        var totalIncome = await _db.Transactions
            .Where(t => t.Type == TransactionType.Income && t.Date >= start && t.Date <= end)
            .SumAsync(t => t.Amount);

        var totalExpenses = await _db.Transactions
            .Where(t => t.Type == TransactionType.Expense && t.Date >= start && t.Date <= end)
            .SumAsync(t => t.Amount);

        var netSavings = totalIncome - totalExpenses;

        var expensesByCategory = await _db.Transactions
            .Where(t => t.Type == TransactionType.Expense && t.Date >= start && t.Date <= end)
            .Include(t => t.Category)
            .GroupBy(t => t.Category.Name)
            .Select(g => new CategoryExpense(g.Key, g.Sum(t => t.Amount)))
            .OrderByDescending(x => x.Total)
            .ToListAsync();

        return new FinancialSummary(
            new DatePeriod(start, end),
            totalIncome,
            totalExpenses,
            netSavings,
            expensesByCategory
        );
    }

    public async Task<IEnumerable<MonthlyTrend>> GetTrendsAsync(int months = 6)
    {
        var startDate = DateTime.UtcNow.AddMonths(-months);

        var monthlyTrends = await _db.Transactions
            .Where(t => t.Date >= startDate)
            .GroupBy(t => new { t.Date.Year, t.Date.Month, t.Type })
            .Select(g => new MonthlyTrend(
                g.Key.Year,
                g.Key.Month,
                g.Key.Type.ToString(),
                g.Sum(t => t.Amount)
            ))
            .OrderBy(x => x.Year).ThenBy(x => x.Month)
            .ToListAsync();

        return monthlyTrends;
    }
}