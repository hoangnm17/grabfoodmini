using Microsoft.EntityFrameworkCore;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;

namespace RestaurantService.Infrastructure.Repositories;

public class RestaurantRepository : IRestaurantRepository
{
    private readonly AppDbContext _context;

    public RestaurantRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Restaurant>> GetAllAsync()
    {
        return await _context.Restaurants.Where(r => r.IsActive).AsNoTracking().ToListAsync();
    }

    public async Task<Restaurant?> GetByIdAsync(int id)
    {
        return await _context.Restaurants.FindAsync(id);
    }

    public async Task<Restaurant?> GetWithMenusAsync(int id)
    {
        return await _context
            .Restaurants.Include(r => r.Menus.Where(m => m.IsActive))
                .ThenInclude(m => m.Categories.Where(c => c.IsActive))
                    .ThenInclude(c => c.Dishes.Where(d => d.IsAvailable))
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task AddAsync(Restaurant restaurant)
    {
        await _context.Restaurants.AddAsync(restaurant);
    }

    public void Update(Restaurant restaurant)
    {
        _context.Restaurants.Update(restaurant);
    }

    public void Delete(Restaurant restaurant)
    {
        restaurant.IsActive = false; // Soft delete
        _context.Restaurants.Update(restaurant);
    }
}
