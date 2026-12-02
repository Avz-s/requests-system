using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Core.Tests.Fakes;

/// <summary>In-memory reader for the status change tests; only GetAsync is supported.</summary>
internal sealed class FakeRequestReader(params RequestDto[] requests) : IRequestReader
{
    private readonly Dictionary<int, RequestDto> _requests = requests.ToDictionary(r => r.Id);

    public int Reads { get; private set; }

    public Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken)
    {
        Reads++;
        return Task.FromResult(_requests.GetValueOrDefault(id));
    }

    public Task<PagedResult<RequestDto>> ListAsync(RequestListCriteria criteria, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<RequestSummaryDto> GetSummaryAsync(RequestListCriteria criteria, int topAssignees, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<string>> GetAssigneesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<string>> GetOrganizationsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}
