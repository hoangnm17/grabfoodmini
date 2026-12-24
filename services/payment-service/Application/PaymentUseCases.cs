using GrabFood.Contracts;
using PaymentService.Domain;

namespace PaymentService.Application;

public class PaymentUseCases(IPaymentRepository payments, IEventWriter events) : IEventHandler
{
    EventEnvelope Cause(Payment p) =>
        new(
            p.CausationId ?? p.OrderId,
            "",
            1,
            DateTimeOffset.UtcNow,
            "",
            p.CorrelationId,
            null,
            p.OrderId,
            p.OrderId,
            default
        );

    void Emit<T>(Payment p, string name, T data) =>
        events.Add(EventEnvelope.Create(name, "payment-service", p.OrderId, data, Cause(p)));

    void Compensated(Payment p)
    {
        if (!p.CancelRequested || !p.IsFinal || p.LeaseOwner != null || p.CompensationReported)
            return;
        p.CompensationReported = true;
        Emit(p, "PaymentCompensated", new PaymentCompensated(p.OrderId));
    }

    public async Task Handle(EventEnvelope e, CancellationToken ct)
    {
        var p = await payments.Find(e.AggregateId, ct);
        if (e.EventType == "RestaurantOrderAccepted")
        {
            var data = e.Read<RestaurantOrderAccepted>();
            if (p != null)
            {
                if (
                    !p.CancelRequested
                    && (
                        p.ReservationId != data.ReservationId
                        || p.AmountMinor != data.Money.AmountMinor
                    )
                )
                    throw new InvalidDataException("Conflicting payment intent");
                return;
            }
            p = new Payment
            {
                OrderId = data.OrderId,
                ReservationId = data.ReservationId,
                AmountMinor = data.Money.AmountMinor,
                Currency = data.Money.Currency,
                Method = data.PaymentMethod,
                Deadline = DateTimeOffset.Parse(data.Deadline).UtcDateTime,
                CorrelationId = e.CorrelationId,
                CausationId = e.EventId,
            };
            payments.Add(p);
            if (DateTimeOffset.Parse(data.Deadline) <= DateTimeOffset.UtcNow)
            {
                p.State = "FAILED";
                Emit(p, "PaymentFailed", new PaymentFailed(p.OrderId, "payment intent expired"));
            }
        }
        else if (e.EventType is "OrderCancellationRequested" or "OrderCancelled")
        {
            if (p == null)
            {
                p = new Payment
                {
                    OrderId = e.AggregateId,
                    State = "VOIDED",
                    CorrelationId = e.CorrelationId,
                    CausationId = e.EventId,
                };
                payments.Add(p);
            }
            p.RequestCancel();
            p.CausationId = e.EventId;
            // A duplicate business cancellation may be caused by late success; acknowledge again safely.
            if (p.IsFinal && p.CompensationReported)
                Emit(p, "PaymentCompensated", new PaymentCompensated(p.OrderId));
            Compensated(p);
        }
        else
            throw new InvalidDataException("Unsupported Payment event");
    }

    public async Task<PaymentJob?> Claim(string id, CancellationToken ct)
    {
        var p = await payments.Find(id, ct);
        if (
            p == null
            || p.IsFinal
            || p.State == "COMPENSATION_PENDING"
            || p.NextAttemptAt > DateTime.UtcNow
            || p.LeaseUntil > DateTime.UtcNow
        )
            return null;
        if (p.State == "READY" && p.Deadline <= DateTime.UtcNow)
        {
            p.State = "FAILED";
            Emit(
                p,
                "PaymentFailed",
                new PaymentFailed(p.OrderId, "Payment intent expired before provider call")
            );
            Compensated(p);
            return null;
        }
        string action;
        if (p.CancelRequested)
            action = "CANCEL";
        else if (p.State is "PROCESSING" or "UNKNOWN")
            action = "QUERY";
        else if (p.State == "READY")
            action = p.Method == "CASH" ? "CASH" : "CHARGE";
        else
            return null;
        var owner = Guid.NewGuid().ToString("N");
        p.LeaseOwner = owner;
        p.LeaseUntil = DateTime.UtcNow.AddSeconds(60);
        if (p.State == "READY")
            p.State = "PROCESSING";
        return new(p.OrderId, owner, action, p.AmountMinor, p.Currency);
    }

    public async Task Complete(PaymentJob job, ProviderResult result, CancellationToken ct)
    {
        var p =
            await payments.Find(job.OrderId, ct)
            ?? throw new InvalidOperationException("Payment missing");
        if (p.LeaseOwner != job.LeaseOwner)
            return; // stale worker must not overwrite newer completion
        p.LeaseOwner = null;
        p.LeaseUntil = null;
        p.NextAttemptAt = DateTime.UtcNow.AddSeconds(2);
        if (job.Action == "CANCEL")
        {
            if (result.Status == "UNKNOWN")
            {
                var changed = p.State != "UNKNOWN";
                p.State = "UNKNOWN";
                if (changed)
                    Emit(
                        p,
                        "PaymentUncertain",
                        new PaymentUncertain(
                            p.OrderId,
                            "Cancellation waits for unknown charge reconciliation"
                        )
                    );
                return;
            }
            if (result.Status is "REFUNDED" or "VOIDED" or "FAILED")
                p.State = result.Status;
            else
            {
                p.RefundAttempts++;
                p.State = p.RefundAttempts >= 4 ? "COMPENSATION_PENDING" : "REFUND_PENDING";
                p.NextAttemptAt = DateTime.UtcNow.AddSeconds(Math.Pow(2, p.RefundAttempts));
                Emit(
                    p,
                    "PaymentCompensationPending",
                    new PaymentCompensationPending(p.OrderId, "Provider compensation not confirmed")
                );
            }
            Compensated(p);
            return;
        }
        if (result.Status == "SUCCEEDED")
        {
            p.State = p.CancelRequested ? "REFUND_PENDING" : "SUCCEEDED";
            Emit(
                p,
                "PaymentSucceeded",
                new PaymentSucceeded(
                    p.OrderId,
                    p.ReservationId,
                    new(p.AmountMinor, p.Currency),
                    "payment:" + p.OrderId
                )
            );
        }
        else if (result.Status is "FAILED" or "VOIDED")
        {
            p.State = "FAILED";
            Emit(
                p,
                "PaymentFailed",
                new PaymentFailed(p.OrderId, "Provider definitively declined charge")
            );
            Compensated(p);
        }
        else
        {
            var firstUnknown = p.State != "UNKNOWN";
            p.State = "UNKNOWN";
            if (firstUnknown)
                Emit(
                    p,
                    "PaymentUncertain",
                    new PaymentUncertain(
                        p.OrderId,
                        "Charge result unknown; reconciliation scheduled"
                    )
                );
        }
        if (p.CancelRequested && job.Action == "CASH")
        {
            p.State = "VOIDED";
            Compensated(p);
        }
    }

    public async Task RetryCompensation(string id, CancellationToken ct)
    {
        var p = await payments.Find(id, ct) ?? throw new ArgumentException("Payment not found");
        if (p.State != "COMPENSATION_PENDING")
            throw new InvalidOperationException("No exhausted compensation to retry");
        p.State = "REFUND_PENDING";
        p.RefundAttempts = 0;
        p.NextAttemptAt = DateTime.UtcNow;
    }
}
