using System.Text.Json.Serialization;

namespace HomeACCBlazor.Models;

public class Transaction
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public int CategoryId { get; set; }
    
    [JsonPropertyName("type")]
    public string TransactionType { get; set; } = string.Empty;
    
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Description { get; set; }
    public string? Notes { get; set; }
    
    // Navigation properties for display
    public string? CategoryName { get; set; }
    public string? AccountName { get; set; }
    public string Currency { get; set; } = "USD";
    
    // Helper method to format amount with currency
    public string FormattedAmount => $"{(TransactionType == "Income" ? "+" : "-")}{Amount:N2} {Currency}";
}