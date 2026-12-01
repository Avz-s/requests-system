using Microsoft.EntityFrameworkCore;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Api.Commands;

/// <summary>
/// `dotnet Api.dll migrate`: applies pending EF Core migrations and exits.
/// Run once by the `setup` Compose service before the API starts, so several
/// API instances never race to migrate. Throws (non-zero exit) on failure.
/// On a brand-new database EF logs one failed SELECT on __EFMigrationsHistory
/// before creating that table; that line is expected.
/// </summary>
internal static partial class MigrateCommand
{
    public const string Name = "migrate";

    public static async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RequestsDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(MigrateCommand));

        await db.Database.MigrateAsync(cancellationToken);

        var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).Count();
        LogDone(logger, applied);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database schema is up to date ({Count} migration(s) applied in total)")]
    private static partial void LogDone(ILogger logger, int count);
}
