using RestaurantService.Domain.Entities;

namespace RestaurantService.Domain.Interfaces;

public interface IDishRepository
{
    Task<IEnumerable<Dish>> GetAllAsync(int? categoryId = null, int? restaurantId = null);
    Task<Dish?> GetByIdAsync(int id);
    Task<Dish?> GetWithDetailsAsync(int id);
    Task AddAsync(Dish dish);
    void Update(Dish dish);
    void Delete(Dish dish);
    Task<bool> ExistsAsync(int id);
}
