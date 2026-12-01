using Microsoft.EntityFrameworkCore;

namespace RequestsSystem.Infrastructure.Persistence;

/// <summary>EF Core context for the requests database. Registered as scoped.</summary>
public sealed class RequestsDbContext(DbContextOptions<RequestsDbContext> options) : DbContext(options)
{
    public DbSet<RequestEntity> Requests => Set<RequestEntity>();

    public DbSet<StatusHistoryEntity> StatusHistory => Set<StatusHistoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RequestsDbContext).Assembly);
    }
}
