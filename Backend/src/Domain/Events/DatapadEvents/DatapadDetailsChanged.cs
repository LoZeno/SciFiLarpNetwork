namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>Records every new detail of an edit in one event; folders and files have events of their own.</summary>
public sealed record DatapadDetailsChanged(
    Guid DatapadId,
    string Name,
    string NormalizedName,
    string? Description,
    string AccessCode,
    int HackingDifficulty,
    DateTimeOffset OccurredAtUtc);
