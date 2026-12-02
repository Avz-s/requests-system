namespace RequestsSystem.Core.Tests.Fakes;

/// <summary>A clock with sub-microsecond ticks, to show the service trims them like PostgreSQL.</summary>
internal sealed class FixedTime : TimeProvider
{
    public static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero).AddTicks(1234567);

    public override DateTimeOffset GetUtcNow() => Now;
}
