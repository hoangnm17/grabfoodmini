using GrabFood.Contracts;
using Microsoft.EntityFrameworkCore;

namespace GrabFood.Messaging;

// Technical persistence records only; business entities and DbContext belong to each service.
public class OutboxMessage
{
    public string Id { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? LeaseOwner { get; set; }
    public DateTime? LeaseUntil { get; set; }
    public int Attempts { get; set; }
}

public class InboxMessage
{
    public string Consumer { get; set; } = "";
    public string EventId { get; set; } = "";
    public DateTime ProcessedAt { get; set; }
}

public interface IMessageStore : IEventWriter, ILocalTransaction
{
    Task Process(string consumer, EventEnvelope e, IEventHandler handler, CancellationToken ct);
    Task<OutboxMessage?> Claim(string owner, CancellationToken ct);
    Task Sent(string id, string owner, CancellationToken ct);
}

public static class MessageModel
{
    public static void AddMessaging(this ModelBuilder model)
    {
        model.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(200);
            e.Property(x => x.LeaseOwner).HasMaxLength(100);
            e.HasIndex(x => new
            {
                x.SentAt,
                x.LeaseUntil,
                x.CreatedAt,
            });
        });
        model.Entity<InboxMessage>(e =>
        {
            e.ToTable("InboxMessages");
            e.HasKey(x => new { x.Consumer, x.EventId });
            e.Property(x => x.Consumer).HasMaxLength(100);
            e.Property(x => x.EventId).HasMaxLength(200);
        });
    }
}
