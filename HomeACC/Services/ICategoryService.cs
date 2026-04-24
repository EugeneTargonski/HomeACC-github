using HomeACC.Models;

namespace HomeACC.Services;

public interface ICategoryService
{
    Task<IEnumerable<Category>> GetCategoriesAsync();
    Task<Category?> GetCategoryByIdAsync(int id);
    Task<IEnumerable<Category>> GetParentCategoriesAsync();
    Task<Category> CreateCategoryAsync(Category category);
    Task<bool> UpdateCategoryAsync(int id, Category category);
    Task<bool> DeleteCategoryAsync(int id);
}