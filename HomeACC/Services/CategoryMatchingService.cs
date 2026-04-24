using HomeACC.Models;

namespace HomeACC.Services;

public interface ICategoryMatchingService
{
    string NormalizeCategoryName(string categoryName);
    Task<Category?> FindSimilarCategoryAsync(string suggestedName, IEnumerable<Category> existingCategories);
    bool AreSimilar(string name1, string name2, double threshold = 0.8);
}

public class CategoryMatchingService : ICategoryMatchingService
{
    // Normalization rules: singular, lowercase, without common suffixes
    private static readonly Dictionary<string, string> CategoryAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        // Singular forms
        { "Transfers", "Transfer" },
        { "Transports", "Transport" },
        { "Transportation", "Transport" },
        { "Payments", "Payment" },
        { "Online Payments", "Payment" },
        { "Online Payment", "Payment" },
        
        // Simplified forms
        { "Health & Beauty", "Health" },
        { "Health and Beauty", "Health" },
        { "Healthcare", "Health" },
        { "Medical", "Health" },
        
        { "Sports & Outdoors", "Sports" },
        { "Sports and Outdoors", "Sports" },
        { "Fitness", "Sports" },
        
        { "Groceries & Food", "Groceries" },
        { "Food", "Groceries" },
        { "Food & Dining", "Dining" },
        
        { "Utilities & Bills", "Utilities" },
        { "Bills", "Utilities" },
        
        { "Entertainment & Leisure", "Entertainment" },
        { "Leisure", "Entertainment" }
    };

    public string NormalizeCategoryName(string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
            return categoryName;

        var trimmed = categoryName.Trim();
        
        // Check if we have a direct alias
        if (CategoryAliases.TryGetValue(trimmed, out var normalized))
            return normalized;

        // Remove common suffixes/prefixes
        var cleaned = trimmed
            .Replace("Online ", "", StringComparison.OrdinalIgnoreCase)
            .Replace(" & ", " ", StringComparison.OrdinalIgnoreCase)
            .Replace(" and ", " ", StringComparison.OrdinalIgnoreCase);

        // Remove trailing 's' for plural (simple heuristic)
        if (cleaned.EndsWith("s", StringComparison.OrdinalIgnoreCase) && 
            cleaned.Length > 3 && 
            !cleaned.EndsWith("ss", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[..^1];
        }

        return cleaned;
    }

    public async Task<Category?> FindSimilarCategoryAsync(
        string suggestedName, 
        IEnumerable<Category> existingCategories)
    {
        var normalizedSuggested = NormalizeCategoryName(suggestedName);

        foreach (var category in existingCategories)
        {
            var normalizedExisting = NormalizeCategoryName(category.Name);
            
            // Exact match after normalization
            if (normalizedExisting.Equals(normalizedSuggested, StringComparison.OrdinalIgnoreCase))
            {
                return category;
            }
            
            // Fuzzy match
            if (AreSimilar(normalizedSuggested, normalizedExisting))
            {
                return category;
            }
        }

        return await Task.FromResult<Category?>(null);
    }

    public bool AreSimilar(string name1, string name2, double threshold = 0.8)
    {
        if (string.IsNullOrWhiteSpace(name1) || string.IsNullOrWhiteSpace(name2))
            return false;

        var n1 = name1.ToLowerInvariant();
        var n2 = name2.ToLowerInvariant();

        // Exact match
        if (n1 == n2) return true;

        // One contains the other
        if (n1.Contains(n2) || n2.Contains(n1)) return true;

        // Levenshtein distance similarity
        var distance = LevenshteinDistance(n1, n2);
        var maxLength = Math.Max(n1.Length, n2.Length);
        var similarity = 1.0 - (double)distance / maxLength;

        return similarity >= threshold;
    }

    private static int LevenshteinDistance(string s1, string s2)
    {
        var matrix = new int[s1.Length + 1, s2.Length + 1];

        for (int i = 0; i <= s1.Length; i++)
            matrix[i, 0] = i;

        for (int j = 0; j <= s2.Length; j++)
            matrix[0, j] = j;

        for (int i = 1; i <= s1.Length; i++)
        {
            for (int j = 1; j <= s2.Length; j++)
            {
                int cost = s1[i - 1] == s2[j - 1] ? 0 : 1;

                matrix[i, j] = Math.Min(
                    Math.Min(matrix[i - 1, j] + 1, matrix[i, j - 1] + 1),
                    matrix[i - 1, j - 1] + cost);
            }
        }

        return matrix[s1.Length, s2.Length];
    }
}