namespace SciFiLarpNetwork.Backend.Domain.Events.TalentEvents;

/// <param name="TalentGroups">Requirement groups of talents: every group must be met, by any one of its talents.</param>
public sealed record TalentPrerequisitesChanged( // NOSONAR S2368: Guid[][] is the stored-event and JSON shape of prerequisite groups
    Guid TalentId,
    Guid[] SpeciesIds,
    Guid[] CharacterTypeIds,
    Guid[][] TalentGroups,
    DateTimeOffset OccurredAtUtc);
