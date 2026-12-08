namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="FreePoints">
/// Experience points minus the current cost of each owned skill, multiplied by its purchase count. It is negative
/// when a skill's cost was raised after it was bought.
/// </param>
/// <param name="TalentLimit">
/// The character type's talent limit, otherwise the species'; <see langword="null"/> is no limit.
/// </param>
/// <param name="ExtraTalents">Talents allowed beyond the limit by skills with Gives Extra Talent.</param>
/// <param name="CountedTalents">Picked talents that are not baseline talents; only these count against the limit.</param>
/// <param name="Talents">Baseline talents first, then picked talents in the order they were picked.</param>
/// <param name="BaselineTalents">One row for the species and one for the character type, when the character has them.</param>
/// <param name="Skills">The character's skills, in name order.</param>
/// <param name="Version">The character version; saving talents and skills changes it.</param>
public sealed record CharacterSkillsSummary(
    Guid CharacterId,
    string CharacterName,
    int ExperiencePoints,
    long FreePoints,
    int? TalentLimit,
    int ExtraTalents,
    int CountedTalents,
    IReadOnlyList<CharacterTalentSummary> Talents,
    IReadOnlyList<CharacterBaselineSummary> BaselineTalents,
    IReadOnlyList<CharacterSkillPurchaseSummary> Skills,
    long Version)
{
    /// <summary>Whether the character has more counted talents than its limit plus extra talents allow.</summary>
    public bool IsOverTalentLimit => TalentLimit is { } limit && CountedTalents > limit + ExtraTalents;

    public bool HasOutOfDateBaselineTalents => BaselineTalents.Any(baseline => baseline.IsOutOfDate);
}
