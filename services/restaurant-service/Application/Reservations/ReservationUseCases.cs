using System.Globalization;
using System.Text.Json;
using GrabFood.Contracts;

namespace RestaurantService.Application.Reservations;

public class ReservationUseCases(IReservationRepository reservations, IEventWriter events)
    : IEventHandler
{
    void Released(string orderId, EventEnvelope cause) =>
        events.Add(
            EventEnvelope.Create(
                "ReservationReleased",
                "restaurant-service",
                orderId,
                new ReservationReleased(orderId),
                cause
            )
        );

    public async Task Handle(EventEnvelope e, CancellationToken ct)
    {
        var r = await reservations.Find(e.AggregateId, ct);

        switch (e.EventType)
        {
            case "OrderCreated":
                if (r != null)
                {
                    if (r.State == "RELEASED")
                        Released(r.OrderId, e);
                    return;
                }
                var data = e.Read<OrderCreated>();
                var quote =
                    DateTimeOffset.Parse(data.Deadline, CultureInfo.InvariantCulture)
                    <= DateTimeOffset.UtcNow
                        ? new ReservationQuote([], "0", "Order expired")
                        : await reservations.Reserve(data.RestaurantId, data.Items, ct);
                r = new()
                {
                    OrderId = data.OrderId,
                    RestaurantId = data.RestaurantId,
                    ItemsJson = JsonSerializer.Serialize(quote.Items, EventEnvelope.Json),
                    AmountMinor = quote.AmountMinor,
                    State = quote.Rejection == null ? "HELD" : "REJECTED",
                };
                reservations.Add(r);
                if (quote.Rejection != null)
                    events.Add(
                        EventEnvelope.Create(
                            "RestaurantOrderRejected",
                            "restaurant-service",
                            r.OrderId,
                            new RestaurantOrderRejected(r.OrderId, quote.Rejection),
                            e
                        )
                    );
                else
                    events.Add(
                        EventEnvelope.Create(
                            "RestaurantOrderAccepted",
                            "restaurant-service",
                            r.OrderId,
                            new RestaurantOrderAccepted(
                                r.OrderId,
                                data.RestaurantId,
                                "reservation:" + r.OrderId,
                                quote.Items,
                                new(quote.AmountMinor, "VND"),
                                data.PaymentMethod,
                                data.Deadline
                            ),
                            e
                        )
                    );
                break;

            case "OrderCancellationRequested":

            case "OrderCancelled":
                if (r == null)
                {
                    r = new() { OrderId = e.AggregateId, State = "RELEASED" };
                    reservations.Add(r);
                }
                else if (r.State == "HELD")
                {
                    await reservations.Release(
                        JsonSerializer.Deserialize<PricedItem[]>(r.ItemsJson, EventEnvelope.Json)!,
                        ct
                    );
                    r.State = "RELEASED";
                }
                else if (r.State == "REJECTED")
                    r.State = "RELEASED";
                if (r.State == "COMMITTED")
                    throw new InvalidOperationException("Cannot release a committed reservation");
                Released(r.OrderId, e);
                break;

            case "OrderConfirmed":
                if (r == null)
                    throw new InvalidOperationException("Reservation not yet available");
                if (r.State == "HELD")
                    r.State = "COMMITTED";
                // RELEASED tombstone never becomes HELD/COMMITTED due to a late event.
                break;

            default:
                throw new InvalidDataException("Unsupported Restaurant event");
        }
    }
}
