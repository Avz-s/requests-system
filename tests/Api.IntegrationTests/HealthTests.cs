using System.Net;

namespace RequestsSystem.Api.IntegrationTests;

public sealed class HealthTests(TestAppFactory factory)
{
    [Fact]
    public async Task Ready_returns_200_when_database_is_reachable()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
