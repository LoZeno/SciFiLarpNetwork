using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <summary>
/// The stored baseline talent and skills are replaced with the current ones of the character's character type and species.
/// </summary>
public sealed record CharacterBaselinesUpdated(
    Guid CharacterId,
    Guid? CharacterTypeBaselineTalentId,
    BaselineSkill[] SpeciesBaselineSkills,
    DateTimeOffset OccurredAtUtc);
