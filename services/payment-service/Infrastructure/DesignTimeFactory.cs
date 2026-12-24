using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PaymentService.Infrastructure;

public class DesignTimeFactory : IDesignTimeDbContextFactory<PaymentDb>
{
    public PaymentDb CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<PaymentDb>()
                .UseSqlServer(
                    Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
                        ?? "Server=localhost;Database=DesignTimeOnly;Integrated Security=True;TrustServerCertificate=True"
                )
                .Options
        );
}
