using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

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

        // One pooled data source per process; the DbContext (T4) will reuse it.
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));

        return services;
    }
}
