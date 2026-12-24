using GrabFood.Contracts;
using OrderService.Application;

namespace OrderService.Infrastructure;

public class DeadlineWorker(IServiceScopeFactory scopes, ILogger<DeadlineWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var read = scopes.CreateScope();
                var ids = await read
                    .ServiceProvider.GetRequiredService<IOrderRepository>()
                    .Expired(DateTime.UtcNow, ct);
                foreach (var id in ids)
                {
                    using var scope = scopes.CreateScope();
                    await scope
                        .ServiceProvider.GetRequiredService<ILocalTransaction>()
                        .Execute(
                            id,
                            t =>
                                scope
                                    .ServiceProvider.GetRequiredService<OrderUseCases>()
                                    .Cancel(id, "deadline exceeded", t),
                            ct
                        );
                }
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(e, "Deadline sweep deferred");
            }
            await Task.Delay(1000, ct);
        }
    }
}
