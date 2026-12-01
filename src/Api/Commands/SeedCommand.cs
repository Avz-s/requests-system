using System.Globalization;
using RequestsSystem.Infrastructure.Seeding;

namespace RequestsSystem.Api.Commands;

/// <summary>
/// `dotnet Api.dll seed [--count N] [--reset | --if-empty]`.
/// Applies migrations first, so it also works on a brand-new database.
/// Compose `setup` runs `seed --if-empty`; reviewers reset with
/// `docker compose run --rm setup seed --reset`.
/// </summary>
internal static partial class SeedCommand
{
    public const string Name = "seed";
    public const int DefaultCount = 100_000;
    private const int MaxCount = 1_000_000;

    public static async Task<int> RunAsync(IServiceProvider services, string[] options, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedCommand));

        if (!TryParse(options, out var count, out var reset, out var onlyIfEmpty, out var error))
        {
            LogInvalidArguments(logger, error);
            return 2;
        }

        await MigrateCommand.RunAsync(services, cancellationToken);

        var outcome = await services.GetRequiredService<RequestSeeder>().SeedAsync(count, reset, onlyIfEmpty, cancellationToken);
        if (outcome.Skipped)
        {
            LogSkipped(logger);
        }
        else
        {
            LogSeeded(logger, outcome.Requests, outcome.HistoryRows, outcome.Duration.TotalSeconds);
        }

        return 0;
    }

    internal static bool TryParse(string[] options, out int count, out bool reset, out bool onlyIfEmpty, out string error)
    {
        count = DefaultCount;
        reset = false;
        onlyIfEmpty = false;
        error = string.Empty;

        for (var i = 0; i < options.Length; i++)
        {
            switch (options[i])
            {
                case "--reset":
                    reset = true;
                    break;
                case "--if-empty":
                    onlyIfEmpty = true;
                    break;
                case "--count" when i + 1 < options.Length
                    && int.TryParse(options[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                    && parsed is >= 1 and <= MaxCount:
                    count = parsed;
                    i++;
                    break;
                case "--count":
                    error = $"--count needs a whole number from 1 to {MaxCount}.";
                    return false;
                default:
                    error = $"Unknown option '{options[i]}'. Usage: seed [--count N] [--reset | --if-empty]";
                    return false;
            }
        }

        if (reset && onlyIfEmpty)
        {
            error = "--reset and --if-empty cannot be combined.";
            return false;
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Invalid seed arguments: {Error}")]
    private static partial void LogInvalidArguments(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Requests already exist; seeding skipped")]
    private static partial void LogSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded {Requests} requests and {HistoryRows} history rows in {Seconds:F1} s")]
    private static partial void LogSeeded(ILogger logger, int requests, int historyRows, double seconds);
}
