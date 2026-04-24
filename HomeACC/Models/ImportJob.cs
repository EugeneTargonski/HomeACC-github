namespace HomeACC.Models;

public class ImportJob
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public int AccountId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public ImportJobStatus Status { get; set; } = ImportJobStatus.Processing;
    public int TotalChunks { get; set; }
    public int ProcessedChunks { get; set; }
    public int TransactionsFound { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public ImportResult? Result { get; set; }
    public List<string> Errors { get; set; } = [];
}

public enum ImportJobStatus
{
    Processing,
    Completed,
    Failed
}