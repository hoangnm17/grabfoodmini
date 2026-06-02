namespace RestaurantService.Domain.Interfaces;

public interface IUnitOfWork : IDisposable
{
    IDishRepository Dishes { get; }
    ICategoryRepository Categories { get; }
    Task<int> SaveChangesAsync();
    Task BeginTransactionAsync();
    Task CommitTransactionAsync();
    Task RollbackTransactionAsync();
}
