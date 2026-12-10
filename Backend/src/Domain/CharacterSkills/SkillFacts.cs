namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

/// <summary>The catalog data of a skill that the character skill rules depend on.</summary>
/// <param name="GivesExtraTalent">Whether each purchase of the skill raises the character's talent limit by one.</param>
public sealed record SkillFacts(
    Guid SkillId,
    int Cost,
    bool IsMultiPurchase,
    bool IsArchived,
    IReadOnlyList<Guid> TalentIds,
    IReadOnlyList<IReadOnlyList<Guid>> PrerequisiteGroups,
    bool GivesExtraTalent);
