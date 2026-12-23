using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GrabFood.Contracts;
using OrderService.Domain;

namespace OrderService.Application;

public class OrderUseCases(IOrderRepository orders, IEventWriter events)
{
    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    public static string RequestKey(string owner, string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 200)
            throw new ArgumentException("Idempotency-Key (1-200 characters) required");
        return Hash(owner + ":" + key);
    }

    public async Task<Order> Create(
        string owner,
        string key,
        CreateOrder request,
        CancellationToken ct
    )
    {
        if (
            string.IsNullOrWhiteSpace(request.RestaurantId)
            || request.RestaurantId.Length > 200
            || request.Items == null
            || request.Items.Length is < 1 or > 50
            || request.Items.Any(x =>
                string.IsNullOrWhiteSpace(x.DishId ?? x.MenuItemId)
                || (x.DishId ?? x.MenuItemId)!.Length > 200
                || x.Quantity is < 1 or > 100
            )
            || request.Fulfillment is not ("DINE_IN" or "DELIVERY")
            || request.PaymentMethod is not ("CASH" or "ONLINE")
            || request.TableId?.Length > 200
        )
            throw new ArgumentException("Invalid order");

        var items = request
            .Items.Select(x => new RequestedItem(x.DishId ?? x.MenuItemId!, x.Quantity))
            .OrderBy(x => x.DishId)
            .ToArray();
        if (items.Select(x => x.DishId).Distinct().Count() != items.Length)
            throw new ArgumentException("Duplicate dish IDs");

        var hash = Hash(
            JsonSerializer.Serialize(
                new
                {
                    request.RestaurantId,
                    request.Fulfillment,
                    request.PaymentMethod,
                    request.TableId,
                    items,
                },
                EventEnvelope.Json
            )
        );

        var existing = await orders.FindRequest(key, ct);
        if (existing != null)
        {
            if (existing.RequestHash != hash)
                throw new InvalidOperationException("Idempotency key reused with different body");
            return existing;
        }

        var order = new Order
        {
            Id = Guid.NewGuid().ToString("N"),
            OwnerId = owner,
            RequestKey = key,
            RequestHash = hash,
            RestaurantId = request.RestaurantId,
            TableId = request.TableId,
            Fulfillment = request.Fulfillment,
            PaymentMethod = request.PaymentMethod,
            ItemsJson = JsonSerializer.Serialize(items, EventEnvelope.Json),
            Deadline = DateTime.UtcNow.AddMinutes(5),
        };
        orders.Add(order);
        events.Add(
            EventEnvelope.Create(
                "OrderCreated",
                "order-service",
                order.Id,
                new OrderCreated(
                    order.Id,
                    order.RestaurantId,
                    items,
                    order.Fulfillment,
                    order.PaymentMethod,
                    order.Deadline.ToString("O")
                )
            )
        );
        return order;
    }

    public Task<Order?> Get(string id, CancellationToken ct) => orders.Find(id, ct);

    public Task<Order[]> History(string owner, CancellationToken ct) => orders.History(owner, ct);

    public async Task Cancel(string id, string reason, CancellationToken ct)
    {
        var order = await orders.Find(id, ct) ?? throw new ArgumentException("Order not found");
        if (order.BeginCancel(reason))
            RequestCancel(order);
    }

    public void RequestCancel(Order order, EventEnvelope? cause = null) =>
        events.Add(
            EventEnvelope.Create(
                "OrderCancellationRequested",
                "order-service",
                order.Id,
                new OrderCancellationRequested(
                    order.Id,
                    string.IsNullOrEmpty(order.Reason) ? "late payment" : order.Reason
                ),
                cause
            )
        );
}
