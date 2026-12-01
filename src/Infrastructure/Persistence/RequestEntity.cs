using RequestsSystem.Core.Domain;

namespace RequestsSystem.Infrastructure.Persistence;

/// <summary>Row in `requests`. Never returned from the API; queries project to DTOs.</summary>
public sealed class RequestEntity
{
    public int Id { get; set; }

    public required string Title { get; set; }

    public required string OrganizationName { get; set; }

    public RequestStatus Status { get; set; }

    public RequestPriority Priority { get; set; }

    /// <summary>Handler name; null means unassigned (Q05).</summary>
    public string? AssignedTo { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency version; incremented by every status change (Q16).</summary>
    public int Version { get; set; }
}
