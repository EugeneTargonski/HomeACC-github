using HomeACC.Models;

namespace HomeACC.Services;

public interface IAIParserService
{
    Task<ImportResult> ParseTransactionsAsync(
        string fileContent, 
        ImportFileType fileType, 
        string? userInstructions = null,
        IProgress<(int current, int total, int transactionsFound)>? progress = null);
    
    Task<string?> SuggestCategoryAsync(string description);
}