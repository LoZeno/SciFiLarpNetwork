namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;

/// <param name="TalentLimit">The most talents its characters can pick; <see langword="null"/> is no limit.</param>
/// <param name="BaselineTalentId">The talent a character receives, outside the limit, when this entry is picked.</param>
public sealed record CharacterTypeCreated(
    Guid CharacterTypeId,
    string Name,
    string NormalizedName,
    int? TalentLimit,
    Guid? BaselineTalentId,
    DateTimeOffset OccurredAtUtc);
