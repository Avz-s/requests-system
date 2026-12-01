using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Infrastructure.Persistence;
using RequestsSystem.Infrastructure.Queries;
using RequestsSystem.Infrastructure.Seeding;
using RequestsSystem.Infrastructure.StatusChanges;

namespace RequestsSystem.Infrastructure;

/// <summary>Registers infrastructure services (database access).</summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "Requests";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        // One pooled data source per process, shared by EF Core and raw Npgsql work (health check, COPY seeding).
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddDbContext<RequestsDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));
        services.AddSingleton<RequestSeeder>();
        services.AddScoped<IRequestReader, RequestReader>();
        services.AddScoped<IRequestStatusStore, RequestStatusStore>();

        return services;
    }
}
