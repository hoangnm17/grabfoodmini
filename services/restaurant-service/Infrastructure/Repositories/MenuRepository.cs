using Microsoft.EntityFrameworkCore;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;

namespace RestaurantService.Infrastructure.Repositories;

public class MenuRepository : IMenuRepository
{
    private readonly AppDbContext _context;

    public MenuRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Menu>> GetAllAsync(int? restaurantId = null)
    {
        var query = _context.Menus.Where(m => m.IsActive).AsQueryable();

        if (restaurantId.HasValue)
        {
            query = query.Where(m => m.RestaurantId == restaurantId.Value);
        }

        return await query.AsNoTracking().ToListAsync();
    }

    public async Task<Menu?> GetByIdAsync(int id)
    {
        return await _context.Menus.FindAsync(id);
    }

    public async Task<Menu?> GetFullMenuAsync(int id)
    {
        return await _context
            .Menus.Include(m => m.Restaurant)
            .Include(m => m.Categories.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder))
                .ThenInclude(c => c.Dishes.Where(d => d.IsAvailable))
                    .ThenInclude(d => d.OptionGroups)
                        .ThenInclude(og => og.Options)
            .FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
    }

    public async Task AddAsync(Menu menu)
    {
        await _context.Menus.AddAsync(menu);
    }

    public void Update(Menu menu)
    {
        _context.Menus.Update(menu);
    }

    public void Delete(Menu menu)
    {
        menu.IsActive = false;
        _context.Menus.Update(menu);
    }
}
