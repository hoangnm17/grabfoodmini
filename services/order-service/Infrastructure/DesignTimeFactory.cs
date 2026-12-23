using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderService.Infrastructure;

public class DesignTimeFactory : IDesignTimeDbContextFactory<OrderDb>
{
    public OrderDb CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<OrderDb>()
                .UseSqlServer(
                    Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
                        ?? "Server=localhost;Database=DesignTimeOnly;Integrated Security=True;TrustServerCertificate=True"
                )
                .Options
        );
}
