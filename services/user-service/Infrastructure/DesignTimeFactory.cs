using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace UserService.Infrastructure;

public class DesignTimeFactory : IDesignTimeDbContextFactory<UserDb>
{
    public UserDb CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<UserDb>()
                .UseSqlServer(
                    Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
                        ?? "Server=localhost;Database=DesignTimeOnly;Integrated Security=True;TrustServerCertificate=True"
                )
                .Options
        );
}
