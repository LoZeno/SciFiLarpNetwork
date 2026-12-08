using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>The baselines a character has from its species (baseline skills) or its character type (a baseline
/// talent).</summary>
/// <param name="EntryName">The name of the character's species or character type.</param>
/// <param name="TalentId">The baseline talent stored on the character; <see langword="null"/> when it has none.</param>
/// <param name="CurrentTalentId">The entry's baseline talent now, which Update baseline talents and skills would
/// store.</param>
/// <param name="Skills">The baseline skills stored on the character, in name order.</param>
/// <param name="CurrentSkills">The entry's baseline skills now, in name order, which Update baseline talents and
/// skills would store.</param>
public sealed record CharacterBaselineSummary(
    CharacterCategoryList List,
    string EntryName,
    Guid? TalentId,
    string? TalentName,
    Guid? CurrentTalentId,
    string? CurrentTalentName,
    IReadOnlyList<BaselineSkillSummary> Skills,
    IReadOnlyList<BaselineSkillSummary> CurrentSkills)
{
    public bool IsOutOfDate =>
        TalentId != CurrentTalentId ||
        !Skills.Select(skill => (skill.SkillId, skill.Count)).ToHashSet()
            .SetEquals(CurrentSkills.Select(skill => (skill.SkillId, skill.Count)));
}
