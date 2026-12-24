using GrabFood.Contracts;
using GrabFood.Messaging;
using PaymentService.Application;

namespace PaymentService.Infrastructure;

public class PaymentWorker(
    IServiceScopeFactory scopes,
    IPaymentProvider provider,
    ILogger<PaymentWorker> log
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var read = scopes.CreateScope();
                var ids = await read
                    .ServiceProvider.GetRequiredService<IPaymentRepository>()
                    .Due(ct);
                foreach (var id in ids)
                {
                    PaymentJob? job = null;
                    using (var claim = scopes.CreateScope())
                        await claim
                            .ServiceProvider.GetRequiredService<ILocalTransaction>()
                            .Execute(
                                id,
                                async token =>
                                    job = await claim
                                        .ServiceProvider.GetRequiredService<PaymentUseCases>()
                                        .Claim(id, token),
                                ct
                            );
                    if (job == null)
                        continue;
                    ProviderResult result;
                    // No business DB transaction is open during this call. Timeout => UNKNOWN.
                    try
                    {
                        result = job.Action switch
                        {
                            "CASH" => new("SUCCEEDED"),
                            "CHARGE" => await provider.Charge(
                                id,
                                job.AmountMinor,
                                job.Currency,
                                ct
                            ),
                            "QUERY" => await provider.Query(id, ct),
                            _ => await provider.CancelOrRefund(id, ct),
                        };
                    }
                    catch (Exception e) when (!ct.IsCancellationRequested)
                    {
                        log.LogWarning(e, "Payment {OrderId} provider result unknown", id);
                        result = new("UNKNOWN");
                    }
                    using var completion = scopes.CreateScope();
                    await completion
                        .ServiceProvider.GetRequiredService<ILocalTransaction>()
                        .Execute(
                            id,
                            t =>
                                completion
                                    .ServiceProvider.GetRequiredService<PaymentUseCases>()
                                    .Complete(job, result, t),
                            ct
                        );
                }
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(e, "Payment recovery sweep deferred");
            }
            await Task.Delay(250, ct);
        }
    }
}
