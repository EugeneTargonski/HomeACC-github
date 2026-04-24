using HomeACCBlazor.Configuration;
using HomeACCBlazor.Models;
using System.Net.Http.Headers;
using System.Net.Http.Json;


namespace HomeACCBlazor.Services;

public class ApiService
{
    private readonly HttpClient _httpClient;
    private readonly IAuthService _authService;
    private readonly ApiSettings _apiSettings;

    public ApiService(HttpClient httpClient, IAuthService authService, ApiSettings apiSettings)
    {
        _httpClient = httpClient;
        _authService = authService;
        _apiSettings = apiSettings;
        _httpClient.BaseAddress = new Uri(_apiSettings.BaseUrl);
        _httpClient.Timeout = TimeSpan.FromMinutes(10);
    }

    private async Task<HttpClient> GetAuthenticatedClientAsync()
    {
        var token = await _authService.GetAccessTokenAsync();
        if (!string.IsNullOrEmpty(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = 
                new AuthenticationHeaderValue("Bearer", token);
        }
        return _httpClient;
    }

    // Accounts
    public async Task<List<Account>?> GetAccountsAsync()
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<List<Account>>("/api/accounts");
    }

    public async Task<Account?> GetAccountAsync(int id)
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<Account>($"/api/accounts/{id}");
    }

    public async Task<Account?> CreateAccountAsync(Account account)
    {
        var client = await GetAuthenticatedClientAsync();
        var response = await client.PostAsJsonAsync("/api/accounts", account);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Account>();
    }

    public async Task<bool> UpdateAccountAsync(int id, Account account)
    {
        var client = await GetAuthenticatedClientAsync();
        var response = await client.PutAsJsonAsync($"/api/accounts/{id}", account);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteAccountAsync(int id)
    {
        var client = await GetAuthenticatedClientAsync();
        var response = await client.DeleteAsync($"/api/accounts/{id}");
        return response.IsSuccessStatusCode;
    }

    // Transactions
    public async Task<List<Transaction>?> GetTransactionsAsync()
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<List<Transaction>>("/api/transactions");
    }

    public async Task<List<Transaction>?> GetTransactionsAsync(DateTime? startDate, DateTime? endDate, int? accountId, int? categoryId)
    {
        var client = await GetAuthenticatedClientAsync();
        var queryParams = new List<string>();

        if (startDate.HasValue)
            queryParams.Add($"startDate={startDate.Value:yyyy-MM-dd}");
        if (endDate.HasValue)
            queryParams.Add($"endDate={endDate.Value:yyyy-MM-dd}");
        if (accountId.HasValue && accountId.Value > 0)
            queryParams.Add($"accountId={accountId.Value}");
        if (categoryId.HasValue && categoryId.Value > 0)
            queryParams.Add($"categoryId={categoryId.Value}");

        var queryString = queryParams.Any() ? "?" + string.Join("&", queryParams) : "";
        return await client.GetFromJsonAsync<List<Transaction>>($"/api/transactions{queryString}");
    }

    public async Task<Transaction?> GetTransactionAsync(int id)
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<Transaction>($"/api/transactions/{id}");
    }

    public async Task<Transaction?> CreateTransactionAsync(Transaction transaction)
    {
        var client = await GetAuthenticatedClientAsync();

        // Map to the request DTO expected by the API
        var request = new TransactionCreateRequest
        {
            AccountId = transaction.AccountId,
            CategoryId = transaction.CategoryId,
            TransactionType = transaction.TransactionType,
            Amount = transaction.Amount,
            Date = transaction.Date,
            Description = transaction.Description,
            Notes = transaction.Notes
        };

        var response = await client.PostAsJsonAsync("/api/transactions", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Transaction>();
    }

    public async Task<bool> UpdateTransactionAsync(int id, Transaction transaction)
    {
        var client = await GetAuthenticatedClientAsync();

        // Map to the request DTO expected by the API
        var request = new TransactionCreateRequest
        {
            AccountId = transaction.AccountId,
            CategoryId = transaction.CategoryId,
            TransactionType = transaction.TransactionType,
            Amount = transaction.Amount,
            Date = transaction.Date,
            Description = transaction.Description,
            Notes = transaction.Notes
        };

        var response = await client.PutAsJsonAsync($"/api/transactions/{id}", request);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteTransactionAsync(int id)
    {
        var client = await GetAuthenticatedClientAsync();
        var response = await client.DeleteAsync($"/api/transactions/{id}");
        return response.IsSuccessStatusCode;
    }

    // Categories
    public async Task<List<Category>?> GetCategoriesAsync()
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<List<Category>>("/api/categories");
    }

    public async Task<Category?> CreateCategoryAsync(Category category)
    {
        var client = await GetAuthenticatedClientAsync();
        var response = await client.PostAsJsonAsync("/api/categories", category);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Category>();
    }

    // Budgets
    public async Task<List<Budget>?> GetBudgetsAsync()
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<List<Budget>>("/api/budgets");
    }

    public async Task<Budget?> CreateBudgetAsync(Budget budget)
    {
        var client = await GetAuthenticatedClientAsync();
        var response = await client.PostAsJsonAsync("/api/budgets", budget);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Budget>();
    }

    // Import
    public async Task<ImportResult?> ParseTransactionsAsync(
        Stream fileStream, 
        string fileName, 
        int accountId, 
        string? instructions = null)
    {
        var client = await GetAuthenticatedClientAsync();
        
        using var content = new MultipartFormDataContent();
        using var streamContent = new StreamContent(fileStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        
        content.Add(streamContent, "file", fileName);
        content.Add(new StringContent(accountId.ToString()), "accountId");
        if (!string.IsNullOrEmpty(instructions))
        {
            content.Add(new StringContent(instructions), "instructions");
        }

        var response = await client.PostAsync("/api/import/parse", content);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ImportResult>();
    }

    public async Task<int> SaveImportedTransactionsAsync(
        List<ImportedTransaction> transactions, 
        int accountId, 
        string userId)
    {
        var client = await GetAuthenticatedClientAsync();
        
        var request = new
        {
            Transactions = transactions,
            AccountId = accountId,
            UserId = userId
        };

        var response = await client.PostAsJsonAsync("/api/import/save", request);
        response.EnsureSuccessStatusCode();
        
        var result = await response.Content.ReadFromJsonAsync<SaveImportResponse>();
        return result?.SavedCount ?? 0;
    }

    public async Task<string?> ParseTransactionsAsyncWithJob(
        Stream fileStream, 
        string fileName, 
        int accountId, 
        string? instructions = null)
    {
        try
        {
            Console.WriteLine($"🌐 API BaseAddress: {_httpClient.BaseAddress}");
            Console.WriteLine($"📤 Calling: POST /api/import/parse-async");
            Console.WriteLine($"📄 File: {fileName}, AccountId: {accountId}");
            
            var client = await GetAuthenticatedClientAsync();
            
            using var content = new MultipartFormDataContent();
            using var streamContent = new StreamContent(fileStream);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            
            content.Add(streamContent, "file", fileName);
            content.Add(new StringContent(accountId.ToString()), "accountId");
            if (!string.IsNullOrEmpty(instructions))
            {
                content.Add(new StringContent(instructions), "instructions");
            }

            Console.WriteLine($"📡 Sending HTTP request...");
            var response = await client.PostAsync("/api/import/parse-async", content);
            Console.WriteLine($"📥 Response status: {response.StatusCode}");
            Console.WriteLine($"📥 Response headers: {string.Join(", ", response.Headers.Select(h => $"{h.Key}={string.Join(",", h.Value)}"))}");
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"❌ Error response: {errorContent}");
                response.EnsureSuccessStatusCode(); // This will throw with details
            }
            
            var responseText = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"📄 Response body: {responseText}");
            
            var result = await response.Content.ReadFromJsonAsync<StartImportResponse>();
            Console.WriteLine($"✅ Received JobId: {result?.JobId}");
            
            return result?.JobId;
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"💥 HTTP Exception in ParseTransactionsAsyncWithJob: {ex.Message}");
            Console.WriteLine($"💥 Status Code: {ex.StatusCode}");
            Console.WriteLine($"💥 Stack trace: {ex.StackTrace}");
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"💥 Exception in ParseTransactionsAsyncWithJob: {ex.GetType().Name}");
            Console.WriteLine($"💥 Message: {ex.Message}");
            Console.WriteLine($"💥 Stack trace: {ex.StackTrace}");
            throw;
        }
    }

    public async Task<ImportJob?> GetImportJobStatusAsync(string jobId)
    {
        var client = await GetAuthenticatedClientAsync();
        return await client.GetFromJsonAsync<ImportJob>($"/api/import/job/{jobId}");
    }

    // AI Consultant
    public async Task<FinancialAdvice?> GetFinancialAdviceAsync(
        DateTime startDate,
        DateTime endDate,
        int? accountId = null,
        string? question = null)
    {
        var client = await GetAuthenticatedClientAsync();
        
        var queryParams = new List<string>
        {
            $"startDate={startDate:yyyy-MM-dd}",
            $"endDate={endDate:yyyy-MM-dd}"
        };

        if (accountId.HasValue)
        {
            queryParams.Add($"accountId={accountId.Value}");
        }

        if (!string.IsNullOrEmpty(question))
        {
            queryParams.Add($"question={Uri.EscapeDataString(question)}");
        }

        var url = $"/api/consultant/advice?{string.Join("&", queryParams)}";
        
        Console.WriteLine($"📤 Calling: GET {url}");
        var response = await client.GetAsync(url);
        
        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"❌ Error response: {errorContent}");
            response.EnsureSuccessStatusCode();
        }

        return await response.Content.ReadFromJsonAsync<FinancialAdvice>();
    }

    // Chat with AI Consultant (streaming)
    public async IAsyncEnumerable<string> StreamChatAsync(
        DateTime startDate,
        DateTime endDate,
        int? accountId,
        List<ChatMessage> conversationHistory,
        string userMessage)
    {
        var client = await GetAuthenticatedClientAsync();

        var request = new
        {
            StartDate = startDate,
            EndDate = endDate,
            AccountId = accountId,
            Messages = conversationHistory.Select(m => new
            {
                Role = m.Role,
                Content = m.Content,
                Timestamp = m.Timestamp
            }).ToList(),
            UserMessage = userMessage
        };

        var response = await client.PostAsJsonAsync("/api/consultant/chat", request);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrEmpty(line)) continue;

            if (line.StartsWith("data: "))
            {
                var data = line.Substring(6);
                if (data == "[DONE]") break;

                // Unescape newlines that were escaped for SSE
                var unescapedData = data.Replace("\\n", "\n");
                yield return unescapedData;
            }
        }
    }
}

public record SaveImportResponse(int SavedCount);
public record StartImportResponse(string JobId);