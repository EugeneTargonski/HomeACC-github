using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Services;

public class AccountService : IAccountService
{
    private readonly HomeAccDbContext _db;

    public AccountService(HomeAccDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<Account>> GetAccountsAsync()
    {
        var accounts = await _db.Accounts
            .Where(a => a.IsActive)
            .OrderBy(a => a.Name)
            .ToListAsync();

        // Calculate balance for each account based on transactions (without loading full transaction objects)
        foreach (var account in accounts)
        {
            account.Balance = await CalculateAccountBalanceAsync(account.Id);
        }

        return accounts;
    }

    private async Task<decimal> CalculateAccountBalanceAsync(int accountId)
    {
        var balance = await _db.Transactions
            .Where(t => t.AccountId == accountId)
            .SumAsync(t => t.Type == TransactionType.Income ? t.Amount : 
                          t.Type == TransactionType.Expense ? -t.Amount : 0);

        return balance;
    }

    private decimal CalculateAccountBalance(ICollection<Transaction> transactions)
    {
        decimal balance = 0;

        foreach (var transaction in transactions)
        {
            switch (transaction.Type)
            {
                case TransactionType.Income:
                    balance += transaction.Amount;
                    break;
                case TransactionType.Expense:
                    balance -= transaction.Amount;
                    break;
                // Transfer transactions are handled separately - they create two transactions
                // One expense from source account, one income to destination account
                case TransactionType.Transfer:
                    // This should not typically happen as transfers create separate income/expense transactions
                    // But if it does, we'll treat it as neutral for this account
                    break;
            }
        }

        return balance;
    }

    public async Task<Account?> GetAccountByIdAsync(int id)
    {
        var account = await _db.Accounts
            .Include(a => a.Transactions)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (account != null)
        {
            account.Balance = CalculateAccountBalance(account.Transactions);
        }

        return account;
    }

    public async Task<Account> CreateAccountAsync(Account account)
    {
        account.CreatedAt = DateTime.UtcNow;
        _db.Accounts.Add(account);
        await _db.SaveChangesAsync();
        return account;
    }

    public async Task<bool> UpdateAccountAsync(int id, Account inputAccount)
    {
        var account = await _db.Accounts.FindAsync(id);

        if (account is null)
        {
            return false;
        }

        account.Name = inputAccount.Name;
        account.Description = inputAccount.Description;
        account.Type = inputAccount.Type;
        account.Balance = inputAccount.Balance;
        account.Currency = inputAccount.Currency;
        account.IsActive = inputAccount.IsActive;
        account.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAccountAsync(int id)
    {
        var account = await _db.Accounts.FindAsync(id);

        if (account is null)
        {
            return false;
        }

        // Delete all transactions associated with this account
        var transactions = await _db.Transactions
            .Where(t => t.AccountId == id)
            .ToListAsync();

        if (transactions.Any())
        {
            _db.Transactions.RemoveRange(transactions);
        }

        // Soft delete the account
        account.IsActive = false;
        account.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<AccountBalance?> GetAccountBalanceAsync(int id)
    {
        var account = await _db.Accounts
            .FirstOrDefaultAsync(a => a.Id == id);

        if (account is null)
        {
            return null;
        }

        var calculatedBalance = await CalculateAccountBalanceAsync(id);
        return new AccountBalance(account.Id, calculatedBalance, account.Currency);
    }
}