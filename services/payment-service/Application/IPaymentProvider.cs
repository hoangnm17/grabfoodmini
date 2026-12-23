namespace PaymentService.Application;

public record ProviderResult(string Status);

public record PaymentJob(
    string OrderId,
    string LeaseOwner,
    string Action,
    string AmountMinor,
    string Currency
);

public interface IPaymentProvider
{
    Task<ProviderResult> Charge(
        string orderId,
        string amount,
        string currency,
        CancellationToken ct
    );
    Task<ProviderResult> Query(string orderId, CancellationToken ct);
    Task<ProviderResult> CancelOrRefund(string orderId, CancellationToken ct);
}
