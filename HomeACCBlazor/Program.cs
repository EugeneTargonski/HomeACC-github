using Azure.Identity;
using HomeACCBlazor.Components;
using HomeACCBlazor.Configuration;
using HomeACCBlazor.Services;
using Microsoft.AspNetCore.Components.Authorization;

var builder = WebApplication.CreateBuilder(args);

// Add Azure Key Vault configuration
var keyVaultName = builder.Configuration["KeyVaultName"];
Console.WriteLine($"Loading configuration from Key Vault: {keyVaultName}");

builder.Configuration.AddAzureKeyVault(
    new Uri(keyVaultName!),
    new DefaultAzureCredential());

// Add services to the container
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddServerSideBlazor(options =>
{
    options.DetailedErrors = builder.Environment.IsDevelopment();
    options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(10);
    options.JSInteropDefaultCallTimeout = TimeSpan.FromMinutes(10);
    options.MaxBufferedUnacknowledgedRenderBatches = 20;
});

// Configure SignalR for long-running operations
builder.Services.AddSignalR(options =>
{
    options.ClientTimeoutInterval = TimeSpan.FromMinutes(10);
    options.HandshakeTimeout = TimeSpan.FromMinutes(2);
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.MaximumReceiveMessageSize = 102400000; // 100MB
});

// Configure Kestrel
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(10);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(10);
});

// Configure HTTP client timeout for API calls
builder.Services.AddHttpClient<ApiService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(10); // Allow 10 minutes for large file processing
});

// Add Authorization services
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<CustomAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => 
    sp.GetRequiredService<CustomAuthenticationStateProvider>());

// Configure Google settings
var googleSettings = new GoogleAuthSettings();
googleSettings.ClientId = builder.Configuration["GoogleClientIdWeb"]!;
googleSettings.Scopes = ["openid", "profile", "email"];

Console.WriteLine($"Blazor using Google Client ID: {googleSettings.ClientId}");
builder.Services.AddSingleton(googleSettings);

// Configure API settings
var apiSettings = new ApiSettings();
apiSettings.BaseUrl = builder.Configuration["ApiBaseUrlLocal"] 
    ?? builder.Configuration["ApiBaseUrl"] 
    ?? "https://localhost:7098";

Console.WriteLine($"Blazor using API Base URL: {apiSettings.BaseUrl}");
builder.Services.AddSingleton(apiSettings);

// Configure Azure OpenAI settings using Options pattern
builder.Services.Configure<AzureOpenAISettings>(
    builder.Configuration.GetSection("AzureOpenAI"));

// Add HttpClient
builder.Services.AddHttpClient();
builder.Services.AddScoped<HttpClient>();

// Add custom services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ApiService>();
builder.Services.AddScoped<TransactionFilterState>();

var app = builder.Build();

// Configure the HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
