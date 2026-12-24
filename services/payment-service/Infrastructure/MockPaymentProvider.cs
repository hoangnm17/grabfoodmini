using GrabFood.Contracts;
using GrabFood.Messaging;
using Microsoft.EntityFrameworkCore;
using PaymentService.Application;

namespace PaymentService.Infrastructure;

public class MockPaymentProvider(IServiceScopeFactory scopes) : IPaymentProvider
{
    async Task<ProviderResult> Operate(
        string orderId,
        string action,
        string amount,
        string currency,
        CancellationToken ct
    )
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDb>();
        ProviderResult result = new("UNKNOWN");
        await scope
            .ServiceProvider.GetRequiredService<ILocalTransaction>()
            .Execute(
                "provider:" + orderId,
                async token =>
                {
                    var key = "charge:" + orderId;
                    var op = await db.ProviderOperations.SingleOrDefaultAsync(
                        x => x.Key == key,
                        token
                    );
                    var mode =
                        (await db.MockScenarios.FindAsync([orderId], token))?.Mode ?? "success";
                    if (op == null)
                    {
                        op = new()
                        {
                            Key = key,
                            AmountMinor = amount,
                            Currency = currency,
                            State =
                                action == "CHARGE"
                                    ? mode switch
                                    {
                                        "failure" => "FAILED",
                                        "timeout" or "late-success" => "UNKNOWN",
                                        _ => "SUCCEEDED",
                                    }
                                    : "VOIDED",
                            SettleAt =
                                mode == "late-success" ? DateTime.UtcNow.AddSeconds(3) : null,
                        };
                        db.ProviderOperations.Add(op);
                    }
                    else if (
                        action == "CHARGE"
                        && op.State != "VOIDED"
                        && (op.AmountMinor != amount || op.Currency != currency)
                    )
                        throw new InvalidOperationException(
                            "Provider idempotency payload mismatch"
                        );
                    if (op.State == "UNKNOWN" && op.SettleAt <= DateTime.UtcNow)
                        op.State = "SUCCEEDED";
                    if (action == "CANCEL")
                    {
                        if (op.State == "UNKNOWN")
                        {
                            result = new("UNKNOWN");
                            return;
                        }
                        if (op.State == "SUCCEEDED")
                        {
                            op.RefundCalls++;
                            if (mode == "refund-failure")
                            {
                                result = new("REFUND_FAILED");
                                return;
                            }
                            var refundKey = "refund:" + orderId;
                            if (
                                !await db.ProviderOperations.AnyAsync(
                                    x => x.Key == refundKey,
                                    token
                                )
                            )
                                db.ProviderOperations.Add(
                                    new()
                                    {
                                        Key = refundKey,
                                        State = "REFUNDED",
                                        AmountMinor = op.AmountMinor,
                                        Currency = op.Currency,
                                    }
                                );
                            op.State = "REFUNDED";
                        }
                        if (op.State == "FAILED")
                            op.State = "VOIDED";
                    }
                    result = new(op.State);
                },
                ct
            );
        return result;
    }

    public async Task<ProviderResult> Charge(
        string orderId,
        string amount,
        string currency,
        CancellationToken ct
    )
    {
        var result = await Operate(orderId, "CHARGE", amount, currency, ct);
        // Simulate a response delayed after the provider has already committed a charge.
        await Task.Delay(1000, ct);
        return result;
    }

    public Task<ProviderResult> Query(string orderId, CancellationToken ct) =>
        Operate(orderId, "QUERY", "0", "VND", ct);

    public Task<ProviderResult> CancelOrRefund(string orderId, CancellationToken ct) =>
        Operate(orderId, "CANCEL", "0", "VND", ct);
}
