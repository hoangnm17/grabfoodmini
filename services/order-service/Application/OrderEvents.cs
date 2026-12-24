using System.Text.Json;
using GrabFood.Contracts;

namespace OrderService.Application;

public class OrderEvents(IOrderRepository orders, IEventWriter events, OrderUseCases useCases)
    : IEventHandler
{
    public async Task Handle(EventEnvelope e, CancellationToken ct)
    {
        var order =
            await orders.Find(e.AggregateId, ct)
            ?? throw new InvalidOperationException("Order not yet available");

        switch (e.EventType)
        {
            case "RestaurantOrderAccepted":
                var accepted = e.Read<RestaurantOrderAccepted>();
                if (
                    order.RestaurantId != accepted.RestaurantId
                    || order.PaymentMethod != accepted.PaymentMethod
                )
                    throw new InvalidDataException("Restaurant snapshot mismatch");
                order.ReservationId = accepted.ReservationId;
                order.AmountMinor = accepted.Money.AmountMinor;
                order.SnapshotJson = JsonSerializer.Serialize(accepted.Items, EventEnvelope.Json);
                if (order.Status != "PENDING" && order.Status != "CONFIRMED")
                    useCases.RequestCancel(order, e);
                break;

            case "PaymentSucceeded":
                var paid = e.Read<PaymentSucceeded>();
                order.PaymentId = paid.PaymentId;
                order.PaymentAmountMinor = paid.Money.AmountMinor;
                order.PaymentReservationId = paid.ReservationId;
                if (order.Status is "CANCELLING" or "CANCELLED" or "REJECTED")
                {
                    if (order.Status != "CANCELLING")
                    {
                        order.Status = "CANCELLING";
                        order.PaymentReleased = false;
                    }
                    useCases.RequestCancel(order, e);
                }
                break;

            case "RestaurantOrderRejected":
                if (order.BeginCancel(e.Read<RestaurantOrderRejected>().Reason, true))
                    useCases.RequestCancel(order, e);
                break;

            case "PaymentFailed":
                if (order.BeginCancel(e.Read<PaymentFailed>().Reason))
                    useCases.RequestCancel(order, e);
                break;

            case "ReservationReleased":
                order.RestaurantReleased = true;
                break;

            case "PaymentCompensated":
                order.PaymentReleased = true;
                break;

            case "PaymentUncertain":
                order.Reason = e.Read<PaymentUncertain>().Reason;
                break;

            case "PaymentCompensationPending":
                order.Reason = e.Read<PaymentCompensationPending>().Reason;
                break;

            default:
                throw new InvalidDataException("Unsupported Order event");
        }
        if (
            order.Status == "PENDING"
            && DateTime.UtcNow >= order.Deadline
            && order.BeginCancel("deadline exceeded")
        )
            useCases.RequestCancel(order, e);
        if (order.Confirm(DateTime.UtcNow))
            events.Add(
                EventEnvelope.Create(
                    "OrderConfirmed",
                    "order-service",
                    order.Id,
                    new OrderConfirmed(order.Id),
                    e
                )
            );
        if (order.CompleteCancel())
            events.Add(
                EventEnvelope.Create(
                    "OrderCancelled",
                    "order-service",
                    order.Id,
                    new OrderCancelled(order.Id, order.Reason),
                    e
                )
            );
    }
}
