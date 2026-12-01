using RequestsSystem.Api.IntegrationTests.TestSupport;

namespace RequestsSystem.Api.IntegrationTests.Requests;

/// <summary>Dropdown values: every distinct handler and organization, once each.</summary>
public sealed class LookupsTests(TestAppFactory factory)
{
    [Fact]
    public async Task Assignees_are_the_distinct_handlers()
    {
        var expected = factory.TestData.Requests.Where(r => r.AssignedTo is not null).Select(r => r.AssignedTo!).ToHashSet(StringComparer.Ordinal);
        using var client = factory.CreateClient();

        var assignees = await ApiJson.GetAsync<List<string>>(client, "/api/lookups/assignees");

        Assert.Equal(expected.Count, assignees.Count);
        Assert.True(expected.SetEquals(assignees));
    }

    [Fact]
    public async Task Organizations_are_the_distinct_organizations()
    {
        var expected = factory.TestData.Requests.Select(r => r.OrganizationName).ToHashSet(StringComparer.Ordinal);
        using var client = factory.CreateClient();

        var organizations = await ApiJson.GetAsync<List<string>>(client, "/api/lookups/organizations");

        Assert.Equal(expected.Count, organizations.Count);
        Assert.True(expected.SetEquals(organizations));
    }
}
