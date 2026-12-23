namespace RestaurantService.Domain.Interfaces;

public interface IUnitOfWork : IDisposable
{
    IRestaurantRepository Restaurants { get; }
    IMenuRepository Menus { get; }
    ICategoryRepository Categories { get; }
    IDishRepository Dishes { get; }
    Task<int> SaveChangesAsync();
    Task BeginTransactionAsync();
    Task CommitTransactionAsync();
    Task RollbackTransactionAsync();
}
