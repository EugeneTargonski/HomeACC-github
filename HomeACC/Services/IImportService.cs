using HomeACC.Models;

namespace HomeACC.Services;

public interface IImportService
{
    Task<ImportResult> ImportTransactionsAsync(
        Stream fileStream,
        string fileName,
        int accountId,
        string? userInstructions = null);
    
    Task<int> SaveImportedTransactionsAsync(
        List<ImportedTransaction> transactions,
        int accountId,
        string userId);

    // New methods for background processing
    string StartBackgroundImport(string fileContent, string fileName, int accountId, string? userInstructions = null);
    ImportJob? GetImportJobStatus(string jobId);
}