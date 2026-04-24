using HomeACC.Models;
using HomeACC.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text;

namespace HomeACC.Endpoints;

public static class ImportEndpoints
{
    public static void MapImportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/import")
            .WithTags("Import")
            .RequireAuthorization();

        // NEW: Start background import job
        group.MapPost("/parse-async", async (
            [FromForm] IFormFile? file,
            [FromForm] int accountId,
            [FromForm] string? instructions,
            IImportService importService,
            ILogger<Program> logger) =>
        {
            try
            {
                logger.LogInformation("🎯 /parse-async endpoint HIT - AccountId: {AccountId}", accountId);
                Console.WriteLine($"🎯 /parse-async endpoint HIT - AccountId: {accountId}");
                
                if (file == null)
                {
                    logger.LogWarning("⚠️ File parameter is null");
                    Console.WriteLine("⚠️ File parameter is null");
                    return Results.BadRequest("No file uploaded - file parameter is null");
                }
                
                if (file.Length == 0)
                {
                    logger.LogWarning("⚠️ File length is 0");
                    Console.WriteLine("⚠️ File length is 0");
                    return Results.BadRequest("File is empty");
                }

                logger.LogInformation("📄 File received: {FileName}, Size: {Size} bytes, ContentType: {ContentType}", 
                    file.FileName, file.Length, file.ContentType);
                Console.WriteLine($"📄 File: {file.FileName}, Size: {file.Length} bytes");

                // Read file content
                logger.LogInformation("📖 Reading file content...");
                Console.WriteLine("📖 Reading file content...");
                
                string fileContent;
                using (var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8))
                {
                    fileContent = await reader.ReadToEndAsync();
                }
                
                logger.LogInformation("✅ File content read: {Length} characters", fileContent.Length);
                Console.WriteLine($"✅ File content read: {fileContent.Length} characters");

                if (string.IsNullOrWhiteSpace(fileContent))
                {
                    logger.LogWarning("⚠️ File content is empty or whitespace");
                    Console.WriteLine("⚠️ File content is empty");
                    return Results.BadRequest("File content is empty");
                }

                // Start background job
                logger.LogInformation("🚀 Calling importService.StartBackgroundImport...");
                Console.WriteLine("🚀 Calling StartBackgroundImport...");
                
                var jobId = importService.StartBackgroundImport(
                    fileContent,
                    file.FileName,
                    accountId,
                    instructions);
                
                logger.LogInformation("✅ Background job started with JobId: {JobId}", jobId);
                Console.WriteLine($"✅ JobId: {jobId}");

                return Results.Ok(new { JobId = jobId });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error in /parse-async endpoint: {Message}", ex.Message);
                logger.LogError("❌ Stack trace: {StackTrace}", ex.StackTrace);
                Console.WriteLine($"❌ Endpoint error: {ex.Message}");
                Console.WriteLine($"❌ Stack: {ex.StackTrace}");
                return Results.Problem($"Error starting import: {ex.Message}");
            }
        })
        .WithName("ParseTransactionsAsync")
        .Produces<object>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status500InternalServerError)
        .DisableAntiforgery();

        // NEW: Get job status
        group.MapGet("/job/{jobId}", (
            string jobId, 
            IImportService importService,
            ILogger<Program> logger) =>
        {
            try
            {
                logger.LogInformation("📊 Getting job status for {JobId}", jobId);
                Console.WriteLine($"📊 Getting status for job {jobId}");
                
                var job = importService.GetImportJobStatus(jobId);
                
                if (job == null)
                {
                    logger.LogWarning("❌ Job {JobId} not found", jobId);
                    Console.WriteLine($"❌ Job {jobId} not found");
                    return Results.NotFound();
                }

                logger.LogInformation("✅ Job {JobId} status: {Status}", jobId, job.Status);
                return Results.Ok(job);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error getting job status for {JobId}", jobId);
                Console.WriteLine($"❌ Error getting job status: {ex.Message}");
                return Results.Problem($"Error getting job status: {ex.Message}");
            }
        })
        .WithName("GetImportJobStatus")
        .Produces<ImportJob>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // ORIGINAL: Synchronous parse (keep for backward compatibility with small files)
        group.MapPost("/parse", async (
            [FromForm] IFormFile file,
            [FromForm] int accountId,
            [FromForm] string? instructions,
            IImportService importService,
            ILogger<Program> logger) =>
        {
            try
            {
                logger.LogInformation("📥 /parse endpoint HIT - File: {FileName}, AccountId: {AccountId}", 
                    file?.FileName, accountId);
                
                if (file == null || file.Length == 0)
                {
                    return Results.BadRequest("No file uploaded");
                }

                using var stream = file.OpenReadStream();
                var result = await importService.ImportTransactionsAsync(
                    stream,
                    file.FileName,
                    accountId,
                    instructions);

                return Results.Ok(result);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error in /parse endpoint");
                return Results.Problem($"Error parsing file: {ex.Message}");
            }
        })
        .WithName("ParseTransactions")
        .Produces<ImportResult>(StatusCodes.Status200OK)
        .DisableAntiforgery();

        group.MapPost("/save", async (
            SaveImportRequest request,
            IImportService importService,
            ILogger<Program> logger) =>
        {
            try
            {
                logger.LogInformation("💾 /save endpoint HIT - {Count} transactions", 
                    request.Transactions.Count);

                var savedCount = await importService.SaveImportedTransactionsAsync(
                    request.Transactions,
                    request.AccountId,
                    request.UserId);

                return Results.Ok(new { SavedCount = savedCount });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error in /save endpoint");
                return Results.Problem($"Error saving transactions: {ex.Message}");
            }
        })
        .WithName("SaveImportedTransactions")
        .Produces<object>(StatusCodes.Status200OK);

        // Add this for testing
        group.MapGet("/test", (ILogger<Program> logger) =>
        {
            logger.LogInformation("✅ TEST endpoint hit!");
            Console.WriteLine("✅ TEST endpoint hit!");
            return Results.Ok(new { Message = "Import endpoints are working!" });
        })
        .WithName("TestImportEndpoint")
        .AllowAnonymous(); // Temporarily allow anonymous for testing
    }
}

public record SaveImportRequest(
    List<ImportedTransaction> Transactions,
    int AccountId,
    string UserId);