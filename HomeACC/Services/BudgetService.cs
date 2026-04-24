using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Services;

public class BudgetService : IBudgetService
{
    private readonly HomeAccDbContext _db;

    public BudgetService(HomeAccDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<Budget>> GetBudgetsAsync(bool activeOnly = true)
    {
        var query = _db.Budgets.Include(b => b.Category).AsQueryable();

        if (activeOnly)
        {
            query = query.Where(b => b.IsActive);
        }

        return await query.OrderBy(b => b.Name).ToListAsync();
    }

    public async Task<Budget?> GetBudgetByIdAsync(int id)
    {
        return await _db.Budgets
            .Include(b => b.Category)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    public async Task<IEnumerable<Budget>> GetActiveBudgetsAsync()
    {
        var now = DateTime.UtcNow;
        return await _db.Budgets
            .Include(b => b.Category)
            .Where(b => b.IsActive && b.StartDate <= now && b.EndDate >= now)
            .ToListAsync();
    }

    public async Task<BudgetProgress?> GetBudgetProgressAsync(int id)
    {
        var budget = await _db.Budgets
            .Include(b => b.Category)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (budget is null)
        {
            return null;
        }

        var spent = await _db.Transactions
            .Where(t => t.CategoryId == budget.CategoryId &&
                       t.Type == TransactionType.Expense &&
                       t.Date >= budget.StartDate &&
                       t.Date <= budget.EndDate)
            .SumAsync(t => t.Amount);

        var remaining = budget.Amount - spent;
        var percentUsed = budget.Amount > 0 ? (spent / budget.Amount) * 100 : 0;

        return new BudgetProgress(
            budget.Id,
            budget.Name,
            budget.Category.Name,
            budget.Amount,
            spent,
            remaining,
            Math.Round(percentUsed, 2),
            budget.StartDate,
            budget.EndDate
        );
    }

    public async Task<Budget> CreateBudgetAsync(Budget budget)
    {
        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == budget.CategoryId);
        if (!categoryExists)
        {
            throw new InvalidOperationException("Invalid CategoryId");
        }

        budget.CreatedAt = DateTime.UtcNow;
        _db.Budgets.Add(budget);
        await _db.SaveChangesAsync();

        return budget;
    }

    public async Task<bool> UpdateBudgetAsync(int id, Budget inputBudget)
    {
        var budget = await _db.Budgets.FindAsync(id);

        if (budget is null)
        {
            return false;
        }

        budget.Name = inputBudget.Name;
        budget.CategoryId = inputBudget.CategoryId;
        budget.Amount = inputBudget.Amount;
        budget.StartDate = inputBudget.StartDate;
        budget.EndDate = inputBudget.EndDate;
        budget.Period = inputBudget.Period;
        budget.IsActive = inputBudget.IsActive;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteBudgetAsync(int id)
    {
        var budget = await _db.Budgets.FindAsync(id);

        if (budget is null)
        {
            return false;
        }

        _db.Budgets.Remove(budget);
        await _db.SaveChangesAsync();
        return true;
    }
}