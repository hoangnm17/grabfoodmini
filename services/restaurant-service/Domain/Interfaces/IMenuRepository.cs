using RestaurantService.Domain.Entities;

namespace RestaurantService.Domain.Interfaces;

public interface IMenuRepository
{
    Task<IEnumerable<Menu>> GetAllAsync(int? restaurantId = null);
    Task<Menu?> GetByIdAsync(int id);
    Task<Menu?> GetFullMenuAsync(int id);
    Task AddAsync(Menu menu);
    void Update(Menu menu);
    void Delete(Menu menu);
}
