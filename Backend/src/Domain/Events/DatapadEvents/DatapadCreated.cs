namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>Starts a datapad's stream, whose identifier the client chose, so a repeated creation collides with it.</summary>
/// <param name="AccessCode">The access code in its stored, upper-case form.</param>
public sealed record DatapadCreated(
    Guid DatapadId,
    string Name,
    string NormalizedName,
    string? Description,
    string AccessCode,
    int HackingDifficulty,
    DateTimeOffset OccurredAtUtc);
