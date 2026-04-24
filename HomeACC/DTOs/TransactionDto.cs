using HomeACC.Models;

namespace HomeACC.DTOs;

public class TransactionDto
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public int CategoryId { get; set; }
    public string Type { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    
    // Flattened navigation properties for Blazor
    public string? CategoryName { get; set; }
    public string? CategoryIcon { get; set; }
    public string? AccountName { get; set; }
    public string Currency { get; set; } = "USD"; // Added currency from account
}