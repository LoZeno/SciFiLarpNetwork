namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;

/// <summary>Changes no character: characters keep the baseline talent stored when the entry was picked.</summary>
public sealed record CharacterTypeDetailsChanged(
    Guid CharacterTypeId,
    string Name,
    string NormalizedName,
    int? TalentLimit,
    Guid? BaselineTalentId,
    DateTimeOffset OccurredAtUtc);
