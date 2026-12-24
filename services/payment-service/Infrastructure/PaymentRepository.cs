using Microsoft.EntityFrameworkCore;
using PaymentService.Application;
using PaymentService.Domain;

namespace PaymentService.Infrastructure;

public class PaymentRepository(PaymentDb db) : IPaymentRepository
{
    public Task<Payment?> Find(string orderId, CancellationToken ct) =>
        db.Payments.SingleOrDefaultAsync(x => x.OrderId == orderId, ct);

    public void Add(Payment payment) => db.Payments.Add(payment);

    public Task<string[]> Due(CancellationToken ct) =>
        db
            .Payments.Where(p =>
                (
                    p.State == "READY"
                    || p.State == "PROCESSING"
                    || p.State == "UNKNOWN"
                    || p.State == "REFUND_PENDING"
                )
                && p.NextAttemptAt <= DateTime.UtcNow
                && (p.LeaseUntil == null || p.LeaseUntil < DateTime.UtcNow)
            )
            .OrderBy(p => p.NextAttemptAt)
            .Select(p => p.OrderId)
            .Take(50)
            .ToArrayAsync(ct);
}
