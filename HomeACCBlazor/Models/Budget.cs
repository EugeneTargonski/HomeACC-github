namespace HomeACCBlazor.Models;

public class Budget
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public decimal Amount { get; set; }
    public string Period { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal Spent { get; set; }
    
    // Navigation property for display
    public string? CategoryName { get; set; }
    
    // Computed property
    public decimal Remaining => Amount - Spent;
    public double PercentUsed => Amount > 0 ? (double)(Spent / Amount) * 100 : 0;
}