using HomeACC.Models;

namespace HomeACC.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(HomeAccDbContext context)
    {
        if (context.Categories.Any())
            return; // DB has been seeded

        var categories = new Category[]
        {
            new() { Name = "Salary", Type = CategoryType.Income, Icon = "💰", Color = "#4CAF50" },
            new() { Name = "Groceries", Type = CategoryType.Expense, Icon = "🛒", Color = "#FF5722" },
            new() { Name = "Utilities", Type = CategoryType.Expense, Icon = "⚡", Color = "#FF9800" },
            new() { Name = "Transportation", Type = CategoryType.Expense, Icon = "🚗", Color = "#2196F3" },
            new() { Name = "Entertainment", Type = CategoryType.Expense, Icon = "🎬", Color = "#9C27B0" }
        };

        context.Categories.AddRange(categories);
        await context.SaveChangesAsync();
    }
}