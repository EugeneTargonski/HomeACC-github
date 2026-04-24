using HomeACC.Models;
using HomeACC.Services;

namespace HomeACC.Endpoints;

public static class BudgetEndpoints
{
    public static void MapBudgetEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/budgets")
            .WithTags("Budgets")
            .RequireAuthorization();

        // GET: api/budgets
        group.MapGet("/", async (IBudgetService service, bool? activeOnly) =>
        {
            var budgets = await service.GetBudgetsAsync(activeOnly ?? true);
            return Results.Ok(budgets);
        })
        .WithName("GetBudgets")
        .Produces<IEnumerable<Budget>>(StatusCodes.Status200OK);

        // GET: api/budgets/{id}
        group.MapGet("/{id:int}", async (int id, IBudgetService service) =>
        {
            var budget = await service.GetBudgetByIdAsync(id);
            return budget is not null ? Results.Ok(budget) : Results.NotFound();
        })
        .WithName("GetBudgetById")
        .Produces<Budget>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // GET: api/budgets/active
        group.MapGet("/active", async (IBudgetService service) =>
        {
            var budgets = await service.GetActiveBudgetsAsync();
            return Results.Ok(budgets);
        })
        .WithName("GetActiveBudgets")
        .Produces<IEnumerable<Budget>>(StatusCodes.Status200OK);

        // GET: api/budgets/{id}/progress
        group.MapGet("/{id:int}/progress", async (int id, IBudgetService service) =>
        {
            var progress = await service.GetBudgetProgressAsync(id);
            return progress is not null ? Results.Ok(progress) : Results.NotFound();
        })
        .WithName("GetBudgetProgress")
        .Produces<BudgetProgress>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // POST: api/budgets
        group.MapPost("/", async (Budget budget, IBudgetService service) =>
        {
            try
            {
                var created = await service.CreateBudgetAsync(budget);
                return Results.Created($"/api/budgets/{created.Id}", created);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        })
        .WithName("CreateBudget")
        .Produces<Budget>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // PUT: api/budgets/{id}
        group.MapPut("/{id:int}", async (int id, Budget budget, IBudgetService service) =>
        {
            var updated = await service.UpdateBudgetAsync(id, budget);
            return updated ? Results.NoContent() : Results.NotFound();
        })
        .WithName("UpdateBudget")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // DELETE: api/budgets/{id}
        group.MapDelete("/{id:int}", async (int id, IBudgetService service) =>
        {
            var deleted = await service.DeleteBudgetAsync(id);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithName("DeleteBudget")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);
    }
}