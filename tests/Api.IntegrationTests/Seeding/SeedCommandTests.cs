using RequestsSystem.Api.Commands;

namespace RequestsSystem.Api.IntegrationTests.Seeding;

public sealed class SeedCommandTests
{
    [Theory]
    [InlineData(new string[0], SeedCommand.DefaultCount, false, false)]
    [InlineData(new[] { "--if-empty" }, SeedCommand.DefaultCount, false, true)]
    [InlineData(new[] { "--reset" }, SeedCommand.DefaultCount, true, false)]
    [InlineData(new[] { "--count", "500", "--reset" }, 500, true, false)]
    public void Valid_options_are_parsed(string[] options, int count, bool reset, bool onlyIfEmpty)
    {
        Assert.True(SeedCommand.TryParse(options, out var parsedCount, out var parsedReset, out var parsedIfEmpty, out var error), error);
        Assert.Equal(count, parsedCount);
        Assert.Equal(reset, parsedReset);
        Assert.Equal(onlyIfEmpty, parsedIfEmpty);
    }

    [Theory]
    [InlineData("--count")]
    [InlineData("--count", "0")]
    [InlineData("--count", "-5")]
    [InlineData("--count", "1000001")]
    [InlineData("--count", "abc")]
    [InlineData("--reset", "--if-empty")]
    [InlineData("--unknown")]
    public void Invalid_options_are_rejected_with_a_message(params string[] options)
    {
        Assert.False(SeedCommand.TryParse(options, out _, out _, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
