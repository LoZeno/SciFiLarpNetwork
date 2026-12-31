namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>A won challenge lets the hacker plant one story in the breach (SPEC-56).</summary>
/// <param name="HackerLevel">The hacker's hacking level at that moment.</param>
public sealed record BreachPlantingWon(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    int HackerLevel,
    Guid ChallengeId,
    DateTimeOffset OccurredAtUtc);
