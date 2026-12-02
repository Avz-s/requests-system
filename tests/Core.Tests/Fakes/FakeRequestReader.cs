using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Core.Tests.Fakes;

/// <summary>In-memory reader for the service tests; supports GetAsync and GetSummaryAsync.</summary>
internal sealed class FakeRequestReader(params RequestDto[] requests) : IRequestReader
{
    private readonly Dictionary<int, RequestDto> _requests = requests.ToDictionary(r => r.Id);

    public int Reads { get; private set; }

    public List<RequestListCriteria> SummaryLoads { get; } = [];

    public Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Reads++;
        return Task.FromResult(_requests.GetValueOrDefault(id));
    }

    public Task<RequestSummaryDto> GetSummaryAsync(RequestListCriteria criteria, int topAssignees, CancellationToken cancellationToken)
    {
        SummaryLoads.Add(criteria);
        return Task.FromResult(new RequestSummaryDto(SummaryLoads.Count, [], [], []));
    }

    public Task<PagedResult<RequestDto>> ListAsync(RequestListCriteria criteria, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<string>> GetAssigneesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<string>> GetOrganizationsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}
