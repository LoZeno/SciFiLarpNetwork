namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>Records every new detail of an edit in one event; folders and files have events of their own.</summary>
/// <param name="IsReadWrite">Whether players may delete files, copy files in and encrypt it (SPEC-66).</param>
public sealed record DatapadDetailsChanged(
    Guid DatapadId,
    string Name,
    string NormalizedName,
    string? Description,
    string AccessCode,
    int HackingDifficulty,
    bool IsReadWrite,
    DateTimeOffset OccurredAtUtc);
