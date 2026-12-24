using RestaurantService.Domain.Entities;

namespace RestaurantService.Domain.Interfaces;

public interface ICategoryRepository
{
    Task<IEnumerable<Category>> GetAllAsync(int? menuId = null, int? restaurantId = null);
    Task<Category?> GetByIdAsync(int id);
    Task AddAsync(Category category);
    void Update(Category category);
    void Delete(Category category);
    Task<bool> ExistsAsync(int id);
}
