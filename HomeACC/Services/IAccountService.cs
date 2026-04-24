using HomeACC.Models;

namespace HomeACC.Services;

public interface IAccountService
{
    Task<IEnumerable<Account>> GetAccountsAsync();
    Task<Account?> GetAccountByIdAsync(int id);
    Task<Account> CreateAccountAsync(Account account);
    Task<bool> UpdateAccountAsync(int id, Account account);
    Task<bool> DeleteAccountAsync(int id);
    Task<AccountBalance?> GetAccountBalanceAsync(int id);
}

public record AccountBalance(int AccountId, decimal Balance, string Currency);