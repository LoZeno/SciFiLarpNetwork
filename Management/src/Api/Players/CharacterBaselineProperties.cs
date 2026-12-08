using SciFiLarpNetwork.Management.Api.CharacterCategories;

namespace SciFiLarpNetwork.Management.Api.Players;

/// <summary>The baselines a character stores from its species (baseline skills) or character type (a baseline
/// talent), and the entry's current ones.</summary>
/// <param name="List">"species" or "characterType".</param>
internal sealed record CharacterBaselineProperties(
    string List,
    string EntryName,
    Guid? TalentId,
    string? TalentName,
    Guid? CurrentTalentId,
    string? CurrentTalentName,
    IReadOnlyList<BaselineSkillProperties>? Skills,
    IReadOnlyList<BaselineSkillProperties>? CurrentSkills,
    bool IsOutOfDate);
