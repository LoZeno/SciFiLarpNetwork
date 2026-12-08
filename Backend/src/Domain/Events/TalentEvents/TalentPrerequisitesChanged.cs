namespace SciFiLarpNetwork.Backend.Domain.Events.TalentEvents;

/// <param name="TalentGroups">Requirement groups of talents: every group must be met, by any one of its talents.</param>
public sealed record TalentPrerequisitesChanged(
    Guid TalentId,
    Guid[] SpeciesIds,
    Guid[] CharacterTypeIds,
    Guid[][] TalentGroups,
    DateTimeOffset OccurredAtUtc);
