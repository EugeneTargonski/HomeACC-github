using Azure.Identity;
using HomeACC.Data;
using HomeACC.Endpoints;
using HomeACC.Middleware;
using HomeACC.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using HomeACC.Configuration;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

// Add Azure Key Vault configuration
var keyVaultName = builder.Configuration["KeyVaultName"];

builder.Configuration.AddAzureKeyVault(
    new Uri(keyVaultName!),
    new DefaultAzureCredential());

// Add DbContext with Azure SQL Database
builder.Services.AddDbContext<HomeAccDbContext>(options =>
{
    var connectionString = builder.Configuration["AzureSqlConnectionString"];
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null);
    });
});

// Register services
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ITransactionService, TransactionService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ICategoryMatchingService, CategoryMatchingService>();
builder.Services.AddScoped<IBudgetService, BudgetService>();
builder.Services.AddScoped<IReportService, ReportService>();

// Azure OpenAI Configuration - Load from Key Vault
builder.Services.Configure<AzureOpenAISettings>(
    builder.Configuration.GetSection("AzureOpenAI"));

// AI Services
builder.Services.AddScoped<IAIParserService, AIParserService>();
builder.Services.AddScoped<IImportService, ImportService>();
builder.Services.AddSingleton<IImportJobTracker, ImportJobTracker>();
builder.Services.AddScoped<IAIConsultantService, AIConsultantService>();

// Add services
builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add Google Authentication
var googleClientId = builder.Configuration["GoogleClientIdWeb"];
Console.WriteLine($"API using Google Client ID: {googleClientId}");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = "https://accounts.google.com";
        options.Audience = googleClientId;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
            ValidateAudience = true,
            ValidAudience = googleClientId,
            ValidateLifetime = true
        };
        
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Console.WriteLine($"❌ Authentication failed: {context.Exception.Message}");
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                var email = context.Principal?.Claims.FirstOrDefault(c => c.Type == "email")?.Value;
                Console.WriteLine($"✅ Token validated for: {email}");
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// Configure Kestrel for long-running requests
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(10);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(10);
});

// Increase HTTP request timeout
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 52428800; // 50MB
    options.ValueLengthLimit = int.MaxValue;
    options.MultipartHeadersLengthLimit = int.MaxValue;
});

var app = builder.Build();

// Seed database
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<HomeAccDbContext>();
    await DbInitializer.SeedAsync(context);
}

// Configure the HTTP request pipeline
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors();

app.Use(async (context, next) =>
{
    Console.WriteLine($"🔍 INCOMING REQUEST: {context.Request.Method} {context.Request.Path}");
    Console.WriteLine($"🔍 Content-Type: {context.Request.ContentType}");
    Console.WriteLine($"🔍 Content-Length: {context.Request.ContentLength}");
    Console.WriteLine($"🔍 Has Auth: {context.Request.Headers.ContainsKey("Authorization")}");
    
    await next();
    
    Console.WriteLine($"🔍 RESPONSE: {context.Response.StatusCode}");
});

// Add this BEFORE UseAuthorization
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/import"))
    {
        Console.WriteLine($"🔍 Request: {context.Request.Method} {context.Request.Path}");
        Console.WriteLine($"🔍 Content-Type: {context.Request.ContentType}");
        Console.WriteLine($"🔍 Has Authorization: {context.Request.Headers.ContainsKey("Authorization")}");
        
        if (context.Request.Headers.ContainsKey("Authorization"))
        {
            var authHeader = context.Request.Headers["Authorization"].ToString();
            Console.WriteLine($"🔍 Auth header length: {authHeader.Length}");
        }
    }
    await next();
});

// Map endpoints
app.MapAccountEndpoints();
app.MapTransactionEndpoints();
app.MapCategoryEndpoints();
app.MapBudgetEndpoints();
app.MapReportEndpoints();
app.MapImportEndpoints();
app.MapConsultantEndpoints();

app.MapGet("/", () => "Home Accounting API - Use /openapi/v1.json to view OpenAPI spec")
    .AllowAnonymous();

app.Run();
