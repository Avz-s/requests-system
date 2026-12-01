using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RequestsSystem.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef migrations add`. Creating a migration does not connect
/// to the database, so the placeholder connection string is never used.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<RequestsDbContext>
{
    public RequestsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<RequestsDbContext>()
            .UseNpgsql("Host=design-time-only")
            .Options);
}
