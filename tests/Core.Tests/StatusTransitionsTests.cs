using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Tests;

/// <summary>Every (from, to) pair is checked against the Q02 matrix.</summary>
public sealed class StatusTransitionsTests
{
    public static TheoryData<RequestStatus, RequestStatus, bool> AllPairs()
    {
        var allowed = new HashSet<(RequestStatus, RequestStatus)>
        {
            (RequestStatus.New, RequestStatus.InProgress),
            (RequestStatus.InProgress, RequestStatus.Waiting),
            (RequestStatus.InProgress, RequestStatus.Completed),
            (RequestStatus.Waiting, RequestStatus.InProgress),
        };

        var data = new TheoryData<RequestStatus, RequestStatus, bool>();
        foreach (var from in Enum.GetValues<RequestStatus>())
        {
            foreach (var to in Enum.GetValues<RequestStatus>())
            {
                data.Add(from, to, allowed.Contains((from, to)));
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void IsAllowed_matches_the_agreed_matrix(RequestStatus from, RequestStatus to, bool expected) =>
        Assert.Equal(expected, StatusTransitions.IsAllowed(from, to));

    [Fact]
    public void Same_status_is_never_allowed()
    {
        foreach (var status in Enum.GetValues<RequestStatus>())
        {
            Assert.False(StatusTransitions.IsAllowed(status, status));
        }
    }

    [Fact]
    public void Completed_is_final() =>
        Assert.Empty(StatusTransitions.AllowedTargets(RequestStatus.Completed));

    [Fact]
    public void AllowedTargets_agrees_with_IsAllowed()
    {
        foreach (var from in Enum.GetValues<RequestStatus>())
        {
            foreach (var to in Enum.GetValues<RequestStatus>())
            {
                Assert.Equal(StatusTransitions.IsAllowed(from, to), StatusTransitions.AllowedTargets(from).Contains(to));
            }
        }
    }
}
