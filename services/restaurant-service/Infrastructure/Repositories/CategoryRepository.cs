using Microsoft.EntityFrameworkCore;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;

namespace RestaurantService.Infrastructure.Repositories;

public class CategoryRepository : ICategoryRepository
{
    private readonly AppDbContext _context;

    public CategoryRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Category>> GetAllAsync(
        int? menuId = null,
        int? restaurantId = null
    )
    {
        var query = _context.Categories.Where(c => c.IsActive).AsQueryable();

        if (menuId.HasValue)
        {
            query = query.Where(c => c.MenuId == menuId.Value);
        }

        if (restaurantId.HasValue)
        {
            query = query.Where(c => c.RestaurantId == restaurantId.Value);
        }

        return await query.OrderBy(c => c.DisplayOrder).AsNoTracking().ToListAsync();
    }

    public async Task<Category?> GetByIdAsync(int id)
    {
        return await _context
            .Categories.Include(c => c.Dishes.Where(d => d.IsAvailable))
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task AddAsync(Category category)
    {
        await _context.Categories.AddAsync(category);
    }

    public void Update(Category category)
    {
        _context.Categories.Update(category);
    }

    public void Delete(Category category)
    {
        category.IsActive = false;
        _context.Categories.Update(category);
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await _context.Categories.AnyAsync(c => c.Id == id);
    }
}
