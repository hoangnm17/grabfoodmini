using GrabFood.Messaging;
using Microsoft.EntityFrameworkCore;
using UserService.Domain;

namespace UserService.Infrastructure;

public class UserDb(DbContextOptions<UserDb> options) : DbContext(options)
{
    public DbSet<UserProfile> Profiles => Set<UserProfile>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.AddMessaging();
        m.Entity<UserProfile>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).HasMaxLength(200);
            e.Property(x => x.LegacyId).HasMaxLength(200);
            e.HasIndex(x => x.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Address).HasMaxLength(1000);
            e.Property(x => x.Avatar).HasMaxLength(2000);
        });
    }
}
