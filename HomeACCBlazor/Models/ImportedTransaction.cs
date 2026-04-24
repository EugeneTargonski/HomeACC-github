using System.Text.Json.Serialization;

namespace HomeACCBlazor.Models;

public class ImportedTransaction
{
    public DateTime Date { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? CategorySuggestion { get; set; }
    
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TransactionType Type { get; set; }
    
    public string? Notes { get; set; }
    public int Confidence { get; set; }
    public bool Selected { get; set; } = true; // Allow users to select/deselect
}

public class ImportResult
{
    public List<ImportedTransaction> Transactions { get; set; } = [];
    public int SuccessCount { get; set; }
    public int FailedCount { get; set; }
    public List<string> Errors { get; set; } = [];
    public string? RawContent { get; set; }
}

public enum ImportFileType
{
    PDF,
    CSV,
    TXT
}