using RequestsSystem.Core.Domain;

namespace RequestsSystem.Infrastructure.Persistence;

/// <summary>Row in `request_status_history`: one per status change (brief §3).</summary>
public sealed class StatusHistoryEntity
{
    public long Id { get; set; }

    public int RequestId { get; set; }

    public RequestStatus PreviousStatus { get; set; }

    public RequestStatus NewStatus { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    public required string ChangedBy { get; set; }
}
