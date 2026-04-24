namespace HomeACCBlazor.Models;

public class TransactionCreateRequest
{
    public int AccountId { get; set; }
    public int CategoryId { get; set; }
    public string TransactionType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Description { get; set; }
    public string? Notes { get; set; }
}
