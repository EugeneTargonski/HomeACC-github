using HomeACC.Data;
using HomeACC.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeACC.Services;

public class CategoryService : ICategoryService
{
    private readonly HomeAccDbContext _db;

    public CategoryService(HomeAccDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<Category>> GetCategoriesAsync()
    {
        return await _db.Categories
            .Include(c => c.SubCategories)
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<Category?> GetCategoryByIdAsync(int id)
    {
        return await _db.Categories
            .Include(c => c.SubCategories)
            .Include(c => c.ParentCategory)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<IEnumerable<Category>> GetParentCategoriesAsync()
    {
        return await _db.Categories
            .Include(c => c.SubCategories)
            .Where(c => c.ParentCategoryId == null && c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<Category> CreateCategoryAsync(Category category)
    {
        if (category.ParentCategoryId.HasValue)
        {
            var parentExists = await _db.Categories.AnyAsync(c => c.Id == category.ParentCategoryId.Value);
            if (!parentExists)
            {
                throw new InvalidOperationException("Invalid ParentCategoryId");
            }
        }

        _db.Categories.Add(category);
        await _db.SaveChangesAsync();
        return category;
    }

    public async Task<bool> UpdateCategoryAsync(int id, Category inputCategory)
    {
        var category = await _db.Categories.FindAsync(id);

        if (category is null)
        {
            return false;
        }

        if (inputCategory.ParentCategoryId == id)
        {
            throw new InvalidOperationException("A category cannot be its own parent");
        }

        category.Name = inputCategory.Name;
        category.Description = inputCategory.Description;
        category.Type = inputCategory.Type;
        category.Icon = inputCategory.Icon;
        category.Color = inputCategory.Color;
        category.ParentCategoryId = inputCategory.ParentCategoryId;
        category.IsActive = inputCategory.IsActive;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteCategoryAsync(int id)
    {
        var category = await _db.Categories.FindAsync(id);

        if (category is null)
        {
            return false;
        }

        var hasTransactions = await _db.Transactions.AnyAsync(t => t.CategoryId == id);
        if (hasTransactions)
        {
            throw new InvalidOperationException("Cannot delete category with existing transactions. Use soft delete instead.");
        }

        category.IsActive = false;
        await _db.SaveChangesAsync();
        return true;
    }
}