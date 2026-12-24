using OrderService.Domain;

namespace OrderService.Application;

public interface IOrderRepository
{
    Task<Order?> Find(string id, CancellationToken ct);
    Task<Order?> FindRequest(string key, CancellationToken ct);
    Task<Order[]> History(string owner, CancellationToken ct);
    Task<string[]> Expired(DateTime now, CancellationToken ct);
    void Add(Order order);
}
