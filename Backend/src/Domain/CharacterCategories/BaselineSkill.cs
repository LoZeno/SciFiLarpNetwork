namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

/// <summary>A skill a species gives its characters, free and without a talent.</summary>
/// <param name="Count">How many times the species gives the skill: 1, or up to <see cref="MaxCount"/> for a
/// multi-purchase skill.</param>
public sealed record BaselineSkill(Guid SkillId, int Count)
{
    public const int MaxCount = 99;

    /// <summary>Each skill at most once, each count from 1 to <see cref="MaxCount"/>.</summary>
    public static bool AreValid(IReadOnlyList<BaselineSkill> skills) =>
        skills.All(skill => skill.Count is >= 1 and <= MaxCount) &&
        skills.Select(skill => skill.SkillId).Distinct().Count() == skills.Count;
}
