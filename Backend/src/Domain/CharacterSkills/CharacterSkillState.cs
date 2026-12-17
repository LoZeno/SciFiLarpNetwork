using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

/// <summary>A character's talents, skills, species, and character type, as stored or as requested.</summary>
/// <param name="TalentIds">The picked talents, in the order they were picked.</param>
/// <param name="BaselineTalentIds">The baseline talent from the character's character type, when it has one.</param>
/// <param name="BaselineSkills">The baseline skills from the character's species.</param>
public sealed record CharacterSkillState(
    IReadOnlyList<Guid> TalentIds,
    IReadOnlyList<Guid> BaselineTalentIds,
    IReadOnlyList<SkillPurchase> Purchases,
    IReadOnlyList<BaselineSkill> BaselineSkills,
    Guid? SpeciesId,
    Guid? CharacterTypeId)
{
    /// <summary>Picked and baseline talents: the talents skills can be bought through.</summary>
    public IReadOnlySet<Guid> OwnedTalentIds => TalentIds.Concat(BaselineTalentIds).ToHashSet();

    /// <summary>Picked talents that are not also baseline talents; only these count against the talent limit.</summary>
    public IReadOnlyList<Guid> CountedTalentIds => TalentIds.Where(talentId => !BaselineTalentIds.Contains(talentId)).ToArray();

    /// <summary>Bought and baseline skills: the skills that meet other skills' prerequisites.</summary>
    public IReadOnlySet<Guid> OwnedSkillIds =>
        Purchases.Select(purchase => purchase.SkillId).Concat(BaselineSkills.Select(skill => skill.SkillId)).ToHashSet();

    public IReadOnlySet<Guid> TalentIdsLostIn(CharacterSkillState requested) =>
        OwnedTalentIds.Except(requested.OwnedTalentIds).ToHashSet();

    public IReadOnlySet<Guid> SkillIdsLostIn(CharacterSkillState requested) =>
        OwnedSkillIds.Except(requested.OwnedSkillIds).ToHashSet();
}
