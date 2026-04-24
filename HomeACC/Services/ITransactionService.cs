using HomeACC.Models;

namespace HomeACC.Services;

public interface ITransactionService
{
    Task<IEnumerable<Transaction>> GetTransactionsAsync(DateTime? startDate, DateTime? endDate, int? accountId, int? categoryId);
    Task<Transaction?> GetTransactionByIdAsync(int id);
    Task<Transaction> CreateTransactionAsync(Transaction transaction);
    Task<bool> UpdateTransactionAsync(int id, Transaction transaction);
    Task<bool> DeleteTransactionAsync(int id);
}