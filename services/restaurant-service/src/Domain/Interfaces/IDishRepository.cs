using RestaurantService.Domain.Entities;

namespace RestaurantService.Domain.Interfaces;

public interface IDishRepository
{
    Task<IEnumerable<Dish>> GetAllAsync(int? categoryId = null);
    Task<Dish?> GetByIdAsync(int id);
    Task<Dish> CreateAsync(Dish dish);
    Task<Dish> UpdateAsync(Dish dish);
    Task<bool> DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
}
