using Microsoft.EntityFrameworkCore;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;

namespace RestaurantService.Infrastructure.Repositories;

public class DishRepository : IDishRepository
{
    private readonly AppDbContext _context;

    public DishRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Dish>> GetAllAsync(int? categoryId = null)
    {
        var query = _context.Dishes.Include(d => d.Category).AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(d => d.CategoryId == categoryId.Value);
        }

        return await query.OrderBy(d => d.Name).ToListAsync();
    }

    public async Task<Dish?> GetByIdAsync(int id)
    {
        return await _context.Dishes
            .Include(d => d.Category)
            .FirstOrDefaultAsync(d => d.Id == id);
    }

    public async Task<Dish> CreateAsync(Dish dish)
    {
        _context.Dishes.Add(dish);
        return dish;
    }

    public async Task<Dish> UpdateAsync(Dish dish)
    {
        _context.Entry(dish).State = EntityState.Modified;
        return dish;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var dish = await _context.Dishes.FindAsync(id);
        if (dish is null) return false;

        _context.Dishes.Remove(dish);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await _context.Dishes.AnyAsync(d => d.Id == id);
    }
}
