using Microsoft.EntityFrameworkCore;
using OrderService.Application;
using OrderService.Domain;

namespace OrderService.Infrastructure;

public class OrderRepository(OrderDb db) : IOrderRepository
{
    public Task<Order?> Find(string id, CancellationToken ct) =>
        db.Orders.SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<Order?> FindRequest(string key, CancellationToken ct) =>
        db.Orders.SingleOrDefaultAsync(x => x.RequestKey == key, ct);

    public Task<Order[]> History(string owner, CancellationToken ct) =>
        db
            .Orders.Where(x => x.OwnerId == owner)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToArrayAsync(ct);

    public Task<string[]> Expired(DateTime now, CancellationToken ct) =>
        db
            .Orders.Where(x => x.Status == "PENDING" && x.Deadline < now)
            .Select(x => x.Id)
            .Take(100)
            .ToArrayAsync(ct);

    public void Add(Order order) => db.Orders.Add(order);
}
