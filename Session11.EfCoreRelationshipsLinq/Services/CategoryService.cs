using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Data;
using TaskMaster.Api.DTOs;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.Services;

public interface ICategoryService
{
    Task<List<CategoryResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken);

    /// <returns>false if the category does not exist. Throws DbUpdateException if it still has tasks.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}

public class CategoryService : ICategoryService
{
    private readonly TaskDbContext _db;

    public CategoryService(TaskDbContext db)
    {
        _db = db;
    }

    // Projection with a count: the database counts the tasks, we never load them.
    public async Task<List<CategoryResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryResponse(c.Id, c.Name, c.Description, c.Tasks.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Name is required.");

        var category = new Category { Name = request.Name.Trim(), Description = request.Description?.Trim() };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);

        return new CategoryResponse(category.Id, category.Name, category.Description, 0);
    }

    // DeleteBehavior.Restrict (exercise sheet, Exercise 1): if tasks still point at this category, SQL Server
    // rejects the DELETE and EF Core throws DbUpdateException. The middleware turns that into HTTP 409.
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
            return false;

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
