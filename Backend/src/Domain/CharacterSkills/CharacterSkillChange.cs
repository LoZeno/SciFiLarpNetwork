namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

/// <summary>A requested replacement of a character's talents and skills, with the catalog data it depends on.</summary>
/// <param name="TalentLimit">The requested state's talent limit, before extra talents; <see langword="null"/> is no limit.</param>
/// <param name="Talents">At least every talent of <paramref name="Current"/> and <paramref name="Requested"/> that exists.</param>
/// <param name="Skills">At least every skill of <paramref name="Current"/> and <paramref name="Requested"/> that exists.</param>
public sealed record CharacterSkillChange(
    int ExperiencePoints,
    int? TalentLimit,
    CharacterSkillState Current,
    CharacterSkillState Requested,
    IReadOnlyDictionary<Guid, TalentFacts> Talents,
    IReadOnlyDictionary<Guid, SkillFacts> Skills);
