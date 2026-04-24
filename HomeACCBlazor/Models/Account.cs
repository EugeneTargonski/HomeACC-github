namespace HomeACCBlazor.Models;

public class Account
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AccountType Type { get; set; }  // Changed from string AccountType
    public decimal Balance { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Color { get; set; }
    public string? Icon { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum AccountType
{
    Cash,
    BankAccount,
    CreditCard,
    Savings,
    Investment,
    Loan,
    Other
}