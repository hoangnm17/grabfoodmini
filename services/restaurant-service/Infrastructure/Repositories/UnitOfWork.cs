using Microsoft.EntityFrameworkCore.Storage;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;

namespace RestaurantService.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IDbContextTransaction? _transaction;

    public IRestaurantRepository Restaurants { get; }
    public IMenuRepository Menus { get; }
    public ICategoryRepository Categories { get; }
    public IDishRepository Dishes { get; }

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
        Restaurants = new RestaurantRepository(_context);
        Menus = new MenuRepository(_context);
        Categories = new CategoryRepository(_context);
        Dishes = new DishRepository(_context);
    }

    public async Task<int> SaveChangesAsync()
    {
        return await _context.SaveChangesAsync();
    }

    public async Task BeginTransactionAsync()
    {
        _transaction = await _context.Database.BeginTransactionAsync();
    }

    public async Task CommitTransactionAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.CommitAsync();
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackTransactionAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync();
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _context.Dispose();
    }
}
