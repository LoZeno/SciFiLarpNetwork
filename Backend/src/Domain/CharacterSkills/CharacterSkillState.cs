namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

/// <summary>A character's talents, skills, species, and character type, as stored or as requested.</summary>
/// <param name="TalentIds">The picked talents, in the order they were picked.</param>
/// <param name="BaselineTalentIds">The baseline talents from the character's species and character type.</param>
public sealed record CharacterSkillState(
    IReadOnlyList<Guid> TalentIds,
    IReadOnlyList<Guid> BaselineTalentIds,
    IReadOnlyList<SkillPurchase> Purchases,
    Guid? SpeciesId,
    Guid? CharacterTypeId)
{
    /// <summary>Picked and baseline talents: the talents skills can be bought through.</summary>
    public IReadOnlySet<Guid> OwnedTalentIds => TalentIds.Concat(BaselineTalentIds).ToHashSet();

    /// <summary>Picked talents that are not also baseline talents; only these count against the talent limit.</summary>
    public IReadOnlyList<Guid> CountedTalentIds => TalentIds.Where(talentId => !BaselineTalentIds.Contains(talentId)).ToArray();
}
