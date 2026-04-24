using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Services;

public class TransactionService : ITransactionService
{
    private readonly HomeAccDbContext _db;

    public TransactionService(HomeAccDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<Transaction>> GetTransactionsAsync(DateTime? startDate, DateTime? endDate, int? accountId, int? categoryId)
    {
        var query = _db.Transactions
            .Include(t => t.Account)
            .Include(t => t.Category)
            .AsQueryable();

        if (startDate.HasValue)
            query = query.Where(t => t.Date >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(t => t.Date <= endDate.Value);

        if (accountId.HasValue)
            query = query.Where(t => t.AccountId == accountId.Value);

        if (categoryId.HasValue)
            query = query.Where(t => t.CategoryId == categoryId.Value);

        return await query.OrderByDescending(t => t.Date).ToListAsync();
    }

    public async Task<Transaction?> GetTransactionByIdAsync(int id)
    {
        return await _db.Transactions
            .Include(t => t.Account)
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<Transaction> CreateTransactionAsync(Transaction transaction)
    {
        var accountExists = await _db.Accounts.AnyAsync(a => a.Id == transaction.AccountId);
        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == transaction.CategoryId);

        if (!accountExists || !categoryExists)
        {
            throw new InvalidOperationException("Invalid AccountId or CategoryId");
        }

        transaction.CreatedAt = DateTime.UtcNow;
        _db.Transactions.Add(transaction);

        // Update account balance
        var account = await _db.Accounts.FindAsync(transaction.AccountId);
        if (account is not null)
        {
            if (transaction.Type == TransactionType.Income)
                account.Balance += transaction.Amount;
            else if (transaction.Type == TransactionType.Expense)
                account.Balance -= transaction.Amount;

            account.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return transaction;
    }

    public async Task<bool> UpdateTransactionAsync(int id, Transaction inputTransaction)
    {
        var transaction = await _db.Transactions.FindAsync(id);

        if (transaction is null)
        {
            return false;
        }

        // Revert old balance change
        var account = await _db.Accounts.FindAsync(transaction.AccountId);
        if (account is not null)
        {
            if (transaction.Type == TransactionType.Income)
                account.Balance -= transaction.Amount;
            else if (transaction.Type == TransactionType.Expense)
                account.Balance += transaction.Amount;
        }

        // Update transaction
        transaction.AccountId = inputTransaction.AccountId;
        transaction.CategoryId = inputTransaction.CategoryId;
        transaction.Type = inputTransaction.Type;
        transaction.Amount = inputTransaction.Amount;
        transaction.Date = inputTransaction.Date;
        transaction.Description = inputTransaction.Description;
        transaction.Notes = inputTransaction.Notes;

        // Apply new balance change
        var newAccount = await _db.Accounts.FindAsync(transaction.AccountId);
        if (newAccount is not null)
        {
            if (transaction.Type == TransactionType.Income)
                newAccount.Balance += transaction.Amount;
            else if (transaction.Type == TransactionType.Expense)
                newAccount.Balance -= transaction.Amount;

            newAccount.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteTransactionAsync(int id)
    {
        var transaction = await _db.Transactions.FindAsync(id);

        if (transaction is null)
        {
            return false;
        }

        // Revert balance change
        var account = await _db.Accounts.FindAsync(transaction.AccountId);
        if (account is not null)
        {
            if (transaction.Type == TransactionType.Income)
                account.Balance -= transaction.Amount;
            else if (transaction.Type == TransactionType.Expense)
                account.Balance += transaction.Amount;

            account.UpdatedAt = DateTime.UtcNow;
        }

        _db.Transactions.Remove(transaction);
        await _db.SaveChangesAsync();
        return true;
    }
}