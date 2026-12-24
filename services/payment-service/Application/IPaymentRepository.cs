using PaymentService.Domain;

namespace PaymentService.Application;

public interface IPaymentRepository
{
    Task<Payment?> Find(string orderId, CancellationToken ct);
    Task<string[]> Due(CancellationToken ct);
    void Add(Payment payment);
}
