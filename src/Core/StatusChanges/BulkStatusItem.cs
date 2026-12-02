namespace RequestsSystem.Core.StatusChanges;

/// <summary>One request in a bulk change and the version the client last read. Nullable so a missing field is a 400.</summary>
public sealed record BulkStatusItem(int? Id, int? ExpectedVersion);
