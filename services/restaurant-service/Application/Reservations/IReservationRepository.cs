using GrabFood.Contracts;
using RestaurantService.Domain.Entities;

namespace RestaurantService.Application.Reservations;

public record ReservationQuote(PricedItem[] Items, string AmountMinor, string? Rejection);

public interface IReservationRepository
{
    Task<OrderReservation?> Find(string orderId, CancellationToken ct);
    void Add(OrderReservation reservation);
    Task<ReservationQuote> Reserve(
        string restaurantId,
        RequestedItem[] items,
        CancellationToken ct
    );
    Task Release(PricedItem[] items, CancellationToken ct);
}
