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

    public async Task<IEnumerable<Dish>> GetAllAsync(
        int? categoryId = null,
        int? restaurantId = null
    )
    {
        var query = _context.Dishes.AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(d => d.CategoryId == categoryId.Value);
        }

        if (restaurantId.HasValue)
        {
            query = query.Where(d => d.RestaurantId == restaurantId.Value);
        }

        return await query.AsNoTracking().ToListAsync();
    }

    public async Task<Dish?> GetByIdAsync(int id)
    {
        return await _context.Dishes.FindAsync(id);
    }

    public async Task<Dish?> GetWithDetailsAsync(int id)
    {
        return await _context
            .Dishes.Include(d => d.Category)
            .Include(d => d.Restaurant)
            .Include(d => d.OptionGroups)
                .ThenInclude(og => og.Options)
            .FirstOrDefaultAsync(d => d.Id == id);
    }

    public async Task AddAsync(Dish dish)
    {
        await _context.Dishes.AddAsync(dish);
    }

    public void Update(Dish dish)
    {
        _context.Dishes.Update(dish);
    }

    public void Delete(Dish dish)
    {
        dish.IsAvailable = false;
        _context.Dishes.Update(dish);
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await _context.Dishes.AnyAsync(d => d.Id == id);
    }
}
