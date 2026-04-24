namespace HomeACCBlazor.Services;

/// <summary>
/// Service to maintain transaction filter state across page navigations
/// </summary>
public class TransactionFilterState
{
    private bool _isInitialized = false;

    public DateTime? FilterStartDate { get; set; }
    public DateTime? FilterEndDate { get; set; }
    public int[] SelectedAccountIds { get; set; } = Array.Empty<int>();
    public int[] SelectedCategoryIds { get; set; } = Array.Empty<int>();
    public string FilterType { get; set; } = "";

    /// <summary>
    /// Initializes the filter with default values (1 month) if not already initialized
    /// </summary>
    public void InitializeIfNeeded()
    {
        if (!_isInitialized)
        {
            // Set default to 1 month
            FilterEndDate = DateTime.Today;
            FilterStartDate = DateTime.Today.AddMonths(-1);
            _isInitialized = true;
        }
    }

    /// <summary>
    /// Updates the filter state with current values
    /// </summary>
    public void UpdateFilters(DateTime? startDate, DateTime? endDate, int[] accountIds, int[] categoryIds, string type)
    {
        FilterStartDate = startDate;
        FilterEndDate = endDate;
        SelectedAccountIds = accountIds;
        SelectedCategoryIds = categoryIds;
        FilterType = type;
        _isInitialized = true;
    }

    /// <summary>
    /// Clears all filters and resets to default (1 month)
    /// </summary>
    public void ClearFilters()
    {
        FilterStartDate = DateTime.Today.AddMonths(-1);
        FilterEndDate = DateTime.Today;
        SelectedAccountIds = Array.Empty<int>();
        SelectedCategoryIds = Array.Empty<int>();
        FilterType = "";
    }
}
