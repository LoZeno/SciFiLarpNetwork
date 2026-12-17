namespace SciFiLarpNetwork.Backend.Domain.Skills;

/// <summary>
/// What a character needs to pick a talent; an empty list sets no requirement.
/// </summary>
/// <param name="SpeciesIds">The character's species must be one of these.</param>
/// <param name="CharacterTypeIds">The character's character type must be one of these.</param>
/// <param name="TalentGroups">Requirement groups of talents, met by a picked or baseline talent.</param>
public sealed record TalentPrerequisites(
    IReadOnlyList<Guid> SpeciesIds,
    IReadOnlyList<Guid> CharacterTypeIds,
    IReadOnlyList<IReadOnlyList<Guid>> TalentGroups)
{
    public static TalentPrerequisites None { get; } = new([], [], []);

    public bool AreMetBy(Guid? speciesId, Guid? characterTypeId, IReadOnlySet<Guid> talentIds) =>
        IsAllowed(SpeciesIds, speciesId) &&
        IsAllowed(CharacterTypeIds, characterTypeId) &&
        PrerequisiteGroups.AreMet(TalentGroups, talentIds);

    /// <summary>Only the prerequisites the character does not meet; the met ones are empty.</summary>
    public TalentPrerequisites UnmetBy(Guid? speciesId, Guid? characterTypeId, IReadOnlySet<Guid> talentIds) =>
        new(IsAllowed(SpeciesIds, speciesId) ? [] : SpeciesIds,
            IsAllowed(CharacterTypeIds, characterTypeId) ? [] : CharacterTypeIds,
            PrerequisiteGroups.Unmet(TalentGroups, talentIds));

    private static bool IsAllowed(IReadOnlyList<Guid> allowed, Guid? entryId) =>
        allowed.Count == 0 || (entryId is { } id && allowed.Contains(id));
}
