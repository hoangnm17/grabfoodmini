using System.Text;
using System.Text.Json;
using GrabFood.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace GrabFood.Messaging;

public class TransportState
{
    public volatile bool Connected;
}

public class RabbitTransport(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<RabbitTransport> log,
    TransportState state
) : BackgroundService
{
    readonly string service =
        config["ServiceName"] ?? throw new InvalidOperationException("ServiceName required");
    public const string Exchange = "grabfood.events.v1";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var backoff = 1;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    Uri = new Uri(
                        config["RabbitMQ:Uri"]
                            ?? throw new InvalidOperationException("RabbitMQ:Uri required")
                    ),
                    AutomaticRecoveryEnabled = false,
                    ConsumerDispatchConcurrency = 1,
                };
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var publish = await connection.CreateChannelAsync(
                    new CreateChannelOptions(true, true),
                    stoppingToken
                );
                await DeclareTopology(publish, stoppingToken);
                await using var consume = await connection.CreateChannelAsync(
                    cancellationToken: stoppingToken
                );
                await using var transfer = await connection.CreateChannelAsync(
                    new CreateChannelOptions(true, true),
                    stoppingToken
                );
                await using var retryChannel = await connection.CreateChannelAsync(
                    cancellationToken: stoppingToken
                );
                await using var retryPublish = await connection.CreateChannelAsync(
                    new CreateChannelOptions(true, true),
                    stoppingToken
                );
                var failure = new TaskCompletionSource(
                    TaskCreationOptions.RunContinuationsAsynchronously
                );
                connection.ConnectionShutdownAsync += (_, _) =>
                {
                    failure.TrySetResult();
                    return Task.CompletedTask;
                };
                consume.ChannelShutdownAsync += (_, _) =>
                {
                    failure.TrySetResult();
                    return Task.CompletedTask;
                };
                retryChannel.ChannelShutdownAsync += (_, _) =>
                {
                    failure.TrySetResult();
                    return Task.CompletedTask;
                };
                await consume.BasicQosAsync(
                    0,
                    ushort.Parse(config["RabbitMQ:Prefetch"] ?? "8"),
                    false,
                    stoppingToken
                );
                await retryChannel.BasicQosAsync(0, 1, false, stoppingToken);
                var consumer = new AsyncEventingBasicConsumer(consume);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    var body = ea.Body.ToArray(); // memory owned by client is only valid within callback
                    var retry = Convert.ToInt32(
                        ea.BasicProperties.Headers != null
                        && ea.BasicProperties.Headers.TryGetValue(
                            "retry-count",
                            out var retryHeader
                        )
                            ? retryHeader
                            : 0
                    );
                    try
                    {
                        var envelope = EventEnvelope.Parse(Encoding.UTF8.GetString(body));
                        using var context = log.BeginScope(
                            new Dictionary<string, object?>
                            {
                                ["service"] = service,
                                ["eventId"] = envelope.EventId,
                                ["orderId"] = envelope.SagaId,
                                ["sagaId"] = envelope.SagaId,
                                ["correlationId"] = envelope.CorrelationId,
                                ["retryCount"] = retry,
                            }
                        );
                        using var scope = scopes.CreateScope();
                        await scope
                            .ServiceProvider.GetRequiredService<IMessageStore>()
                            .Process(
                                service,
                                envelope,
                                scope.ServiceProvider.GetRequiredService<IEventHandler>(),
                                stoppingToken
                            );
                        FaultHooks.CrashOnce(config, "after-commit", envelope.EventId);
                        await consume.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                        log.LogInformation("Event committed and acknowledged");
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        log.LogWarning(
                            ex,
                            "{Service} handling event failed retry={RetryCount}",
                            service,
                            retry
                        );
                        try
                        {
                            var next = retry + 1;
                            var max = int.Parse(config["RabbitMQ:MaxRetries"] ?? "4");
                            var queue =
                                next > max || ex is InvalidDataException or JsonException
                                    ? service + ".dlq"
                                    : service + ".retry";
                            var headers = new Dictionary<string, object?>
                            {
                                ["retry-count"] = next,
                                ["due-at"] = DateTimeOffset
                                    .UtcNow.AddSeconds(Math.Min(60, Math.Pow(2, next)))
                                    .ToUnixTimeMilliseconds(),
                                ["error"] = ex.GetType().Name,
                            };
                            await Publish(
                                transfer,
                                "",
                                queue,
                                body,
                                ea.BasicProperties.MessageId,
                                headers,
                                stoppingToken
                            );
                            await consume.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                        }
                        catch (Exception transferError)
                        {
                            log.LogError(
                                transferError,
                                "Retry transfer failed; original remains unacknowledged"
                            );
                            failure.TrySetResult();
                        }
                    }
                };
                var retryConsumer = new AsyncEventingBasicConsumer(retryChannel);
                retryConsumer.ReceivedAsync += async (_, ea) =>
                {
                    var body = ea.Body.ToArray();
                    try
                    {
                        var due = Convert.ToInt64(
                            ea.BasicProperties.Headers != null
                            && ea.BasicProperties.Headers.TryGetValue("due-at", out var dueHeader)
                                ? dueHeader
                                : 0
                        );
                        var delay = due - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        if (delay > 0)
                            await Task.Delay(
                                TimeSpan.FromMilliseconds(Math.Min(delay, 60000)),
                                stoppingToken
                            );
                        await Publish(
                            retryPublish,
                            "",
                            service,
                            body,
                            ea.BasicProperties.MessageId,
                            ea.BasicProperties.Headers,
                            stoppingToken
                        );
                        await retryChannel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        log.LogError(ex, "Retry pump failed; message remains in retry queue");
                        failure.TrySetResult();
                    }
                };
                var tag = await consume.BasicConsumeAsync(service, false, consumer, stoppingToken);
                var retryTag = await retryChannel.BasicConsumeAsync(
                    service + ".retry",
                    false,
                    retryConsumer,
                    stoppingToken
                );
                state.Connected = true;
                backoff = 1;
                while (!stoppingToken.IsCancellationRequested && !failure.Task.IsCompleted)
                {
                    using var scope = scopes.CreateScope();
                    var store = scope.ServiceProvider.GetRequiredService<IMessageStore>();
                    var owner = Guid.NewGuid().ToString("N");
                    var entry = await store.Claim(owner, stoppingToken);
                    if (entry == null)
                    {
                        await Task.WhenAny(failure.Task, Task.Delay(250, stoppingToken));
                        continue;
                    }
                    var e = EventEnvelope.Parse(entry.Body);
                    await Publish(
                        publish,
                        Exchange,
                        e.EventType + ".v1",
                        Encoding.UTF8.GetBytes(entry.Body),
                        e.EventId,
                        null,
                        stoppingToken
                    );
                    FaultHooks.CrashOnce(config, "after-publish", e.EventId);
                    await store.Sent(entry.Id, owner, stoppingToken);
                    log.LogInformation(
                        "{Service} published eventId={EventId} orderId={OrderId} sagaId={SagaId} correlationId={CorrelationId} retryCount={RetryCount}",
                        service,
                        e.EventId,
                        e.SagaId,
                        e.SagaId,
                        e.CorrelationId,
                        entry.Attempts - 1
                    );
                }
                if (!stoppingToken.IsCancellationRequested)
                    throw new IOException("Rabbit channel closed");
                await consume.BasicCancelAsync(tag, cancellationToken: CancellationToken.None);
                await retryChannel.BasicCancelAsync(
                    retryTag,
                    cancellationToken: CancellationToken.None
                );
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                log.LogError(
                    ex,
                    "{Service} transport unavailable; reconnect in {Delay}s",
                    service,
                    backoff
                );
            }
            finally
            {
                state.Connected = false;
            }
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(backoff), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            backoff = Math.Min(backoff * 2, 30);
        }
    }

    public static Task Publish(
        IChannel channel,
        string exchange,
        string key,
        byte[] body,
        string? id,
        IDictionary<string, object?>? headers,
        CancellationToken ct
    ) =>
        channel
            .BasicPublishAsync(
                exchange,
                key,
                true,
                new BasicProperties
                {
                    ContentType = "application/json",
                    ContentEncoding = "utf-8",
                    Persistent = true,
                    MessageId = id,
                    Headers = headers,
                },
                body,
                ct
            )
            .AsTask();

    public static async Task DeclareTopology(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(
            Exchange,
            ExchangeType.Topic,
            true,
            false,
            cancellationToken: ct
        );
        using var topology = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "contracts/topology.json"))
        );
        foreach (
            var subscriber in topology.RootElement.GetProperty("subscribers").EnumerateObject()
        )
        {
            foreach (var suffix in new[] { "", ".retry", ".dlq" })
                await channel.QueueDeclareAsync(
                    subscriber.Name + suffix,
                    true,
                    false,
                    false,
                    new Dictionary<string, object?> { ["x-queue-type"] = "quorum" },
                    cancellationToken: ct
                );
            foreach (var e in subscriber.Value.EnumerateArray())
                await channel.QueueBindAsync(
                    subscriber.Name,
                    Exchange,
                    e.GetString() + ".v1",
                    cancellationToken: ct
                );
        }
    }
}
