using System.Globalization;
using GrabFood.Contracts;
using Microsoft.EntityFrameworkCore;
using RestaurantService.Application.Reservations;
using RestaurantService.Domain.Entities;
using RestaurantService.Infrastructure.Persistence;

namespace RestaurantService.Infrastructure.Repositories;

public class ReservationRepository(AppDbContext db) : IReservationRepository
{
    public Task<OrderReservation?> Find(string orderId, CancellationToken ct) =>
        db.Set<OrderReservation>().SingleOrDefaultAsync(x => x.OrderId == orderId, ct);

    public void Add(OrderReservation r) => db.Set<OrderReservation>().Add(r);

    public async Task<ReservationQuote> Reserve(
        string restaurantId,
        RequestedItem[] requested,
        CancellationToken ct
    )
    {
        ReservationQuote Reject(string why) => new([], "0", why);
        if (
            !int.TryParse(restaurantId, out var rid)
            || !await db.Restaurants.AnyAsync(x => x.Id == rid && x.IsActive, ct)
        )
            return Reject("Restaurant unavailable");
        if (requested.Select(x => x.DishId).Distinct().Count() != requested.Length)
            return Reject("Duplicate dishes");
        var rows = new List<(Dish dish, int quantity)>();
        var canonicalIds = new HashSet<int>();
        foreach (var item in requested.OrderBy(x => x.DishId, StringComparer.Ordinal))
        {
            if (!int.TryParse(item.DishId, out var id))
                return Reject("Dish unavailable");
            if (!canonicalIds.Add(id))
                return Reject("Duplicate numeric dish IDs");
            // Ordered update locks prevent two Saga reservations from overselling existing stock.
            var dish = await db
                .Dishes.FromSqlInterpolated(
                    $"SELECT * FROM Dishes WITH (UPDLOCK, HOLDLOCK) WHERE Id={id}"
                )
                .SingleOrDefaultAsync(ct);
            if (
                dish == null
                || dish.RestaurantId != rid
                || !dish.IsAvailable
                || dish.StockQuantity < item.Quantity
                || item.Quantity <= 0
            )
                return Reject("Dish unavailable or insufficient stock");
            if (
                dish.Price < 0
                || dish.Price != decimal.Truncate(dish.Price)
                || dish.Price > 9999999999999m
            )
                return Reject("Dish price must be whole VND within supported range");
            rows.Add((dish, item.Quantity));
        }
        var total = rows.Sum(x => checked((long)x.dish.Price * x.quantity));
        if (total > 999999999999999L)
            return Reject("Order amount exceeds supported range");
        var items = rows.Select(x => new PricedItem(
                x.dish.Id.ToString(CultureInfo.InvariantCulture),
                x.dish.Name,
                x.quantity,
                new(((long)x.dish.Price).ToString(CultureInfo.InvariantCulture), "VND")
            ))
            .ToArray();
        foreach (var row in rows)
            row.dish.StockQuantity -= row.quantity;
        return new(items, total.ToString(CultureInfo.InvariantCulture), null);
    }

    public async Task Release(PricedItem[] items, CancellationToken ct)
    {
        foreach (var item in items.OrderBy(x => x.DishId, StringComparer.Ordinal))
        {
            var id = int.Parse(item.DishId, CultureInfo.InvariantCulture);
            var changed = await db
                .Dishes.Where(x => x.Id == id)
                .ExecuteUpdateAsync(
                    x => x.SetProperty(d => d.StockQuantity, d => d.StockQuantity + item.Quantity),
                    ct
                );
            if (changed != 1)
                throw new InvalidOperationException(
                    "Reserved dish missing; compensation requires intervention"
                );
        }
    }
}
