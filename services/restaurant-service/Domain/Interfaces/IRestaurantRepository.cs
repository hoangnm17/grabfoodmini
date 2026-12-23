using RestaurantService.Domain.Entities;

namespace RestaurantService.Domain.Interfaces;

public interface IRestaurantRepository
{
    Task<IEnumerable<Restaurant>> GetAllAsync();
    Task<Restaurant?> GetByIdAsync(int id);
    Task<Restaurant?> GetWithMenusAsync(int id);
    Task AddAsync(Restaurant restaurant);
    void Update(Restaurant restaurant);
    void Delete(Restaurant restaurant);
}
