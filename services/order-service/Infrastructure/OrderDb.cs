using GrabFood.Messaging;
using Microsoft.EntityFrameworkCore;
using OrderService.Domain;

namespace OrderService.Infrastructure;

public class OrderDb(DbContextOptions<OrderDb> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.AddMessaging();
        m.Entity<Order>(e =>
        {
            e.HasKey(x => x.Id);
            foreach (
                var p in new[]
                {
                    "Id",
                    "OwnerId",
                    "RestaurantId",
                    "TableId",
                    "ReservationId",
                    "PaymentReservationId",
                    "PaymentId",
                }
            )
                e.Property<string>(p).HasMaxLength(200);
            e.Property(x => x.RequestKey).HasMaxLength(64);
            e.HasIndex(x => x.RequestKey).IsUnique();
            e.Property(x => x.RequestHash).HasMaxLength(64);
            e.Property(x => x.Version).IsRowVersion();
            e.HasIndex(x => new { x.Status, x.Deadline });
        });
    }
}
