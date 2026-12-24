using GrabFood.Messaging;
using Microsoft.EntityFrameworkCore;
using PaymentService.Domain;

namespace PaymentService.Infrastructure;

public class PaymentDb(DbContextOptions<PaymentDb> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<ProviderOperation> ProviderOperations => Set<ProviderOperation>();
    public DbSet<MockScenario> MockScenarios => Set<MockScenario>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.AddMessaging();
        m.Entity<Payment>(e =>
        {
            e.HasKey(x => x.OrderId);
            e.Property(x => x.OrderId).HasMaxLength(200);
            e.Property(x => x.ReservationId).HasMaxLength(200);
            e.Property(x => x.LeaseOwner).HasMaxLength(100);
            e.Property(x => x.Version).IsRowVersion();
            e.Ignore(x => x.IsFinal);
            e.HasIndex(x => new
            {
                x.State,
                x.NextAttemptAt,
                x.LeaseUntil,
            });
        });
        m.Entity<ProviderOperation>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(220);
        });
        m.Entity<MockScenario>(e =>
        {
            e.HasKey(x => x.OrderId);
            e.Property(x => x.OrderId).HasMaxLength(200);
        });
    }
}
