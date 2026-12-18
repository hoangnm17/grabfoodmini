using System.Data;
using GrabFood.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GrabFood.Messaging;

public class EfMessageStore<TDb>(TDb db, IConfiguration config) : IMessageStore
    where TDb : DbContext
{
    public void Add(EventEnvelope e)
    {
        _ = EventEnvelope.Parse(e.Serialize());
        db.Set<OutboxMessage>()
            .Add(
                new()
                {
                    Id = e.EventId,
                    Body = e.Serialize(),
                    CreatedAt = DateTime.UtcNow,
                }
            );
    }

    public async Task Execute(
        string key,
        Func<CancellationToken, Task> action,
        CancellationToken ct
    )
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    ct
                );
                // All writers of a saga/identity use this transaction-owned lock. Stock additionally
                // uses ordered UPDLOCK/HOLDLOCK. Avoid broad SERIALIZABLE range locks for unrelated orders.
                var resource = "grabfood:" + key;
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DECLARE @result int; EXEC @result = sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result < 0 THROW 51000, 'Application lock timeout', 1;",
                    ct
                );
                await action(ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return;
            }
            catch (Exception e) when (attempt < 4 && IsTransient(e) && !ct.IsCancellationRequested)
            {
                db.ChangeTracker.Clear();
                await Task.Delay(
                    TimeSpan.FromMilliseconds(50 * Math.Pow(2, attempt) + Random.Shared.Next(50)),
                    ct
                );
            }
        }
    }

    public static bool IsTransient(Exception error)
    {
        for (Exception? e = error; e != null; e = e.InnerException)
            if (e is SqlException sql && sql.Number is 1205 or 1222 or 51000)
                return true;
        return false;
    }

    public Task Process(
        string consumer,
        EventEnvelope e,
        IEventHandler handler,
        CancellationToken ct
    ) =>
        Execute(
            e.AggregateId,
            async token =>
            {
                if (
                    await db.Set<InboxMessage>()
                        .AnyAsync(x => x.Consumer == consumer && x.EventId == e.EventId, token)
                )
                    return;
                await handler.Handle(e, token);
                db.Set<InboxMessage>()
                    .Add(
                        new()
                        {
                            Consumer = consumer,
                            EventId = e.EventId,
                            ProcessedAt = DateTime.UtcNow,
                        }
                    );
            },
            ct
        );

    public async Task<OutboxMessage?> Claim(string owner, CancellationToken ct)
    {
        // SQL isolation level can survive a prior local transaction on a pooled connection.
        // READPAST requires READ COMMITTED even when that connection last processed a Saga at SERIALIZABLE.
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            ct
        );
        var now = DateTime.UtcNow;
        var until = now.AddSeconds(int.Parse(config["Outbox:LeaseSeconds"] ?? "60"));
        // Atomic conditional UPDATE, lease recoverable after crash. READPAST avoids competing replicas.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $";WITH candidate AS (SELECT TOP (1) * FROM OutboxMessages WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK) WHERE SentAt IS NULL AND (LeaseUntil IS NULL OR LeaseUntil < {now}) ORDER BY CreatedAt, Id) UPDATE candidate SET LeaseOwner={owner}, LeaseUntil={until}, Attempts=Attempts+1",
            ct
        );
        var claimed = await db.Set<OutboxMessage>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.LeaseOwner == owner && x.SentAt == null, ct);
        await tx.CommitAsync(ct);
        return claimed;
    }

    public Task Sent(string id, string owner, CancellationToken ct) =>
        db.Set<OutboxMessage>()
            .Where(x => x.Id == id && x.LeaseOwner == owner && x.SentAt == null)
            .ExecuteUpdateAsync(
                x =>
                    x.SetProperty(v => v.SentAt, DateTime.UtcNow)
                        .SetProperty(v => v.LeaseOwner, (string?)null)
                        .SetProperty(v => v.LeaseUntil, (DateTime?)null),
                ct
            );
}
