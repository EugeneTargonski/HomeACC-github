using HomeACC.Models;

namespace HomeACC.Services;

public interface IBudgetService
{
    Task<IEnumerable<Budget>> GetBudgetsAsync(bool activeOnly = true);
    Task<Budget?> GetBudgetByIdAsync(int id);
    Task<IEnumerable<Budget>> GetActiveBudgetsAsync();
    Task<BudgetProgress?> GetBudgetProgressAsync(int id);
    Task<Budget> CreateBudgetAsync(Budget budget);
    Task<bool> UpdateBudgetAsync(int id, Budget budget);
    Task<bool> DeleteBudgetAsync(int id);
}

public record BudgetProgress(
    int BudgetId,
    string BudgetName,
    string CategoryName,
    decimal BudgetAmount,
    decimal Spent,
    decimal Remaining,
    decimal PercentUsed,
    DateTime StartDate,
    DateTime EndDate
);