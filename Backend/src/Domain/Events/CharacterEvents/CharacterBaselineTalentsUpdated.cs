namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <summary>The stored baseline talents are replaced with the current ones of the character's species and character type.</summary>
public sealed record CharacterBaselineTalentsUpdated(
    Guid CharacterId,
    Guid? SpeciesBaselineTalentId,
    Guid? CharacterTypeBaselineTalentId,
    DateTimeOffset OccurredAtUtc);
