using HomeACC.Data;
using HomeACC.Models;
using HomeACC.DTOs;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Endpoints;

public static class TransactionEndpoints
{
    public static void MapTransactionEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/transactions")
            .WithTags("Transactions")
            .RequireAuthorization();

        // GET: api/transactions
        group.MapGet("/", async (HomeAccDbContext db, DateTime? startDate, DateTime? endDate, int? accountId, int? categoryId) =>
        {
            var query = db.Transactions
                .Include(t => t.Account)
                .Include(t => t.Category)
                .AsQueryable();

            if (startDate.HasValue)
                query = query.Where(t => t.Date >= startDate.Value);

            if (endDate.HasValue)
                query = query.Where(t => t.Date <= endDate.Value);

            if (accountId.HasValue)
                query = query.Where(t => t.AccountId == accountId.Value);

            if (categoryId.HasValue)
                query = query.Where(t => t.CategoryId == categoryId.Value);

            var transactions = await query.OrderByDescending(t => t.Date).ToListAsync();

            // Map to DTOs
            var dtos = transactions.Select(t => new TransactionDto
            {
                Id = t.Id,
                AccountId = t.AccountId,
                CategoryId = t.CategoryId,
                Type = t.Type.ToString(),
                Amount = t.Amount,
                Date = t.Date,
                Description = t.Description,
                Notes = t.Notes,
                CreatedAt = t.CreatedAt,
                CategoryName = t.Category?.Name,
                CategoryIcon = t.Category?.Icon,
                AccountName = t.Account?.Name,
                Currency = t.Account?.Currency ?? "USD"
            }).ToList();

            return Results.Ok(dtos);
        })
        .WithName("GetTransactions")
        .Produces<List<TransactionDto>>(StatusCodes.Status200OK);

        // GET: api/transactions/{id}
        group.MapGet("/{id:int}", async (int id, HomeAccDbContext db) =>
        {
            var transaction = await db.Transactions
                .Include(t => t.Account)
                .Include(t => t.Category)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (transaction is null)
                return Results.NotFound();

            var dto = new TransactionDto
            {
                Id = transaction.Id,
                AccountId = transaction.AccountId,
                CategoryId = transaction.CategoryId,
                Type = transaction.Type.ToString(),
                Amount = transaction.Amount,
                Date = transaction.Date,
                Description = transaction.Description,
                Notes = transaction.Notes,
                CreatedAt = transaction.CreatedAt,
                CategoryName = transaction.Category?.Name,
                CategoryIcon = transaction.Category?.Icon,
                AccountName = transaction.Account?.Name,
                Currency = transaction.Account?.Currency ?? "USD"
            };

            return Results.Ok(dto);
        })
        .WithName("GetTransactionById")
        .Produces<TransactionDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // POST: api/transactions
        group.MapPost("/", async (TransactionCreateRequest request, HomeAccDbContext db) =>
        {
            // Verify account and category exist
            var accountExists = await db.Accounts.AnyAsync(a => a.Id == request.AccountId);
            var categoryExists = await db.Categories.AnyAsync(c => c.Id == request.CategoryId);

            if (!accountExists || !categoryExists)
            {
                return Results.BadRequest("Invalid AccountId or CategoryId");
            }

            var transaction = new Transaction
            {
                AccountId = request.AccountId,
                CategoryId = request.CategoryId,
                Type = Enum.Parse<TransactionType>(request.TransactionType),
                Amount = request.Amount,
                Date = request.Date,
                Description = request.Description,
                Notes = request.Notes,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            db.Transactions.Add(transaction);
            await db.SaveChangesAsync();

            // Load navigation properties for response
            await db.Entry(transaction).Reference(t => t.Account).LoadAsync();
            await db.Entry(transaction).Reference(t => t.Category).LoadAsync();

            var dto = new TransactionDto
            {
                Id = transaction.Id,
                AccountId = transaction.AccountId,
                CategoryId = transaction.CategoryId,
                Type = transaction.Type.ToString(),
                Amount = transaction.Amount,
                Date = transaction.Date,
                Description = transaction.Description,
                Notes = transaction.Notes,
                CreatedAt = transaction.CreatedAt,
                CategoryName = transaction.Category?.Name,
                CategoryIcon = transaction.Category?.Icon,
                AccountName = transaction.Account?.Name,
                Currency = transaction.Account?.Currency ?? "USD"
            };

            return Results.Created($"/api/transactions/{transaction.Id}", dto);
        })
        .WithName("CreateTransaction")
        .Produces<TransactionDto>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // PUT: api/transactions/{id}
        group.MapPut("/{id:int}", async (int id, TransactionCreateRequest request, HomeAccDbContext db) =>
        {
            var transaction = await db.Transactions.FindAsync(id);

            if (transaction is null)
            {
                return Results.NotFound();
            }

            // Update transaction
            transaction.AccountId = request.AccountId;
            transaction.CategoryId = request.CategoryId;
            transaction.Type = Enum.Parse<TransactionType>(request.TransactionType);
            transaction.Amount = request.Amount;
            transaction.Date = request.Date;
            transaction.Description = request.Description;
            transaction.Notes = request.Notes;
            transaction.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();

            return Results.NoContent();
        })
        .WithName("UpdateTransaction")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE: api/transactions/{id}
        group.MapDelete("/{id:int}", async (int id, HomeAccDbContext db) =>
        {
            var transaction = await db.Transactions.FindAsync(id);

            if (transaction is null)
            {
                return Results.NotFound();
            }

            db.Transactions.Remove(transaction);
            await db.SaveChangesAsync();

            return Results.NoContent();
        })
        .WithName("DeleteTransaction")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }
}

public record TransactionCreateRequest(
    int AccountId,
    int CategoryId,
    string TransactionType,
    decimal Amount,
    DateTime Date,
    string? Description,
    string? Notes
);