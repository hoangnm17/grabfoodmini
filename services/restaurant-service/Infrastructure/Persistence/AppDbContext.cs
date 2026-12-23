using GrabFood.Messaging;
using Microsoft.EntityFrameworkCore;
using RestaurantService.Domain.Entities;

namespace RestaurantService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) { }

    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Menu> Menus => Set<Menu>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<DishOptionGroup> DishOptionGroups => Set<DishOptionGroup>();
    public DbSet<DishOption> DishOptions => Set<DishOption>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.AddMessaging();
        modelBuilder.Entity<OrderReservation>(e =>
        {
            e.HasKey(x => x.OrderId);
            e.Property(x => x.OrderId).HasMaxLength(200);
            e.Property(x => x.Version).IsRowVersion();
        });
        modelBuilder.Entity<Dish>().Property<byte[]>("Version").IsRowVersion();

        // ─── Restaurant ────────────────────────────────────────────────────────
        modelBuilder.Entity<Restaurant>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).IsRequired().HasMaxLength(200);
            entity.Property(r => r.Description).HasMaxLength(1000);
            entity.Property(r => r.Address).IsRequired().HasMaxLength(300);
            entity.Property(r => r.PhoneNumber).HasMaxLength(50);
            entity.Property(r => r.ImageUrl).HasMaxLength(500);
            entity.Property(r => r.OpeningHours).HasMaxLength(100);
            entity.Property(r => r.Rating).HasColumnType("decimal(3,2)").HasDefaultValue(5.0m);
            entity.Property(r => r.IsActive).HasDefaultValue(true);

            entity.HasIndex(r => r.Name);
            entity.HasIndex(r => r.IsActive);
        });

        // ─── Menu ──────────────────────────────────────────────────────────────
        modelBuilder.Entity<Menu>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Name).IsRequired().HasMaxLength(150);
            entity.Property(m => m.Description).HasMaxLength(500);
            entity.Property(m => m.IsActive).HasDefaultValue(true);

            entity
                .HasOne(m => m.Restaurant)
                .WithMany(r => r.Menus)
                .HasForeignKey(m => m.RestaurantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(m => m.RestaurantId);
        });

        // ─── Category ──────────────────────────────────────────────────────────
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
            entity.Property(c => c.Description).HasMaxLength(500);
            entity.Property(c => c.ImageUrl).HasMaxLength(255);
            entity.Property(c => c.DisplayOrder).HasDefaultValue(0);
            entity.Property(c => c.IsActive).HasDefaultValue(true);

            entity
                .HasOne(c => c.Menu)
                .WithMany(m => m.Categories)
                .HasForeignKey(c => c.MenuId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(c => c.Restaurant)
                .WithMany()
                .HasForeignKey(c => c.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.Name);
            entity.HasIndex(c => c.MenuId);
            entity.HasIndex(c => c.RestaurantId);
        });

        // ─── Dish ──────────────────────────────────────────────────────────────
        modelBuilder.Entity<Dish>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Name).IsRequired().HasMaxLength(200);
            entity.Property(d => d.Price).HasColumnType("decimal(18,2)");
            entity.Property(d => d.Description).HasMaxLength(1000);
            entity.Property(d => d.ImageUrl).HasMaxLength(500);
            entity.Property(d => d.Unit).HasMaxLength(50);
            entity.Property(d => d.StockQuantity).HasDefaultValue(100);
            entity.Property(d => d.IsAvailable).HasDefaultValue(true);

            entity
                .HasOne(d => d.Restaurant)
                .WithMany(r => r.Dishes)
                .HasForeignKey(d => d.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity
                .HasOne(d => d.Category)
                .WithMany(c => c.Dishes)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(d => d.Name);
            entity.HasIndex(d => d.RestaurantId);
            entity.HasIndex(d => d.CategoryId);
        });

        // ─── DishOptionGroup ───────────────────────────────────────────────────
        modelBuilder.Entity<DishOptionGroup>(entity =>
        {
            entity.HasKey(og => og.Id);
            entity.Property(og => og.Name).IsRequired().HasMaxLength(150);

            entity
                .HasOne(og => og.Dish)
                .WithMany(d => d.OptionGroups)
                .HasForeignKey(og => og.DishId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(og => og.DishId);
        });

        // ─── DishOption ────────────────────────────────────────────────────────
        modelBuilder.Entity<DishOption>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Name).IsRequired().HasMaxLength(150);
            entity
                .Property(o => o.AdditionalPrice)
                .HasColumnType("decimal(18,2)")
                .HasDefaultValue(0.0m);
            entity.Property(o => o.IsAvailable).HasDefaultValue(true);

            entity
                .HasOne(o => o.DishOptionGroup)
                .WithMany(og => og.Options)
                .HasForeignKey(o => o.DishOptionGroupId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(o => o.DishOptionGroupId);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = ChangeTracker
            .Entries()
            .Where(e =>
                e.Entity is Domain.Entities.EntityBase
                && (e.State == EntityState.Added || e.State == EntityState.Modified)
            );

        foreach (var entry in entries)
        {
            var entity = (Domain.Entities.EntityBase)entry.Entity;
            entity.UpdatedAt = DateTime.UtcNow;

            if (entry.State == EntityState.Added)
            {
                entity.CreatedAt = DateTime.UtcNow;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
