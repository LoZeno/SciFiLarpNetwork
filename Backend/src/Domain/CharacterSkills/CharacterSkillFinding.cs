namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

/// <param name="SkillIds">
/// The skills the problem is about: for <see cref="CharacterSkillProblem.RequiredByOtherSkills"/>, the owned skills
/// that still need a removed skill; otherwise the requested skills that break the rule.
/// </param>
/// <param name="TalentIds">
/// The talents the problem is about: for <see cref="CharacterSkillProblem.RequiredByOtherTalents"/>, the talents that
/// still need a lost talent; otherwise the picked talents that break the rule.
/// </param>
public sealed record CharacterSkillFinding(
    CharacterSkillProblem Problem,
    IReadOnlyList<Guid> SkillIds,
    IReadOnlyList<Guid> TalentIds)
{
    public static CharacterSkillFinding None { get; } = new(CharacterSkillProblem.None, [], []);

    public static CharacterSkillFinding ForSkills(CharacterSkillProblem problem, IReadOnlyList<Guid> skillIds) =>
        new(problem, skillIds, []);

    public static CharacterSkillFinding ForTalents(CharacterSkillProblem problem, IReadOnlyList<Guid> talentIds) =>
        new(problem, [], talentIds);
}
