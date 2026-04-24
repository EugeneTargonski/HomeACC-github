using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/categories")
            .WithTags("Categories")
            .RequireAuthorization();

        // GET: api/categories
        group.MapGet("/", async (HomeAccDbContext db) =>
        {
            return await db.Categories
                .Include(c => c.SubCategories)
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .ToListAsync();
        })
        .WithName("GetCategories")
        .Produces<List<Category>>(StatusCodes.Status200OK);

        // GET: api/categories/{id}
        group.MapGet("/{id:int}", async (int id, HomeAccDbContext db) =>
        {
            return await db.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.ParentCategory)
                .FirstOrDefaultAsync(c => c.Id == id)
                is Category category
                    ? Results.Ok(category)
                    : Results.NotFound();
        })
        .WithName("GetCategoryById")
        .Produces<Category>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // GET: api/categories/parent
        group.MapGet("/parent", async (HomeAccDbContext db) =>
        {
            return await db.Categories
                .Include(c => c.SubCategories)
                .Where(c => c.ParentCategoryId == null && c.IsActive)
                .OrderBy(c => c.Name)
                .ToListAsync();
        })
        .WithName("GetParentCategories")
        .Produces<List<Category>>(StatusCodes.Status200OK);

        // POST: api/categories
        group.MapPost("/", async (Category category, HomeAccDbContext db) =>
        {
            // Validate parent category exists if specified
            if (category.ParentCategoryId.HasValue)
            {
                var parentExists = await db.Categories.AnyAsync(c => c.Id == category.ParentCategoryId.Value);
                if (!parentExists)
                {
                    return Results.BadRequest("Invalid ParentCategoryId");
                }
            }

            db.Categories.Add(category);
            await db.SaveChangesAsync();

            return Results.Created($"/api/categories/{category.Id}", category);
        })
        .WithName("CreateCategory")
        .Produces<Category>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // PUT: api/categories/{id}
        group.MapPut("/{id:int}", async (int id, Category inputCategory, HomeAccDbContext db) =>
        {
            var category = await db.Categories.FindAsync(id);

            if (category is null)
            {
                return Results.NotFound();
            }

            // Prevent circular reference
            if (inputCategory.ParentCategoryId == id)
            {
                return Results.BadRequest("A category cannot be its own parent");
            }

            category.Name = inputCategory.Name;
            category.Description = inputCategory.Description;
            category.Type = inputCategory.Type;
            category.Icon = inputCategory.Icon;
            category.Color = inputCategory.Color;
            category.ParentCategoryId = inputCategory.ParentCategoryId;
            category.IsActive = inputCategory.IsActive;

            await db.SaveChangesAsync();

            return Results.NoContent();
        })
        .WithName("UpdateCategory")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status400BadRequest);

        // DELETE: api/categories/{id}
        group.MapDelete("/{id:int}", async (int id, HomeAccDbContext db) =>
        {
            var category = await db.Categories.FindAsync(id);

            if (category is null)
            {
                return Results.NotFound();
            }

            // Check if category has transactions
            var hasTransactions = await db.Transactions.AnyAsync(t => t.CategoryId == id);
            if (hasTransactions)
            {
                return Results.BadRequest("Cannot delete category with existing transactions. Use soft delete instead.");
            }

            // Soft delete
            category.IsActive = false;
            await db.SaveChangesAsync();

            return Results.NoContent();
        })
        .WithName("DeleteCategory")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status400BadRequest);
    }
}