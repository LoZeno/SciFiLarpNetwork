namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>
/// The outcome of saving a character's talents and skills. <see cref="Value"/> holds the saved state when the
/// command succeeded.
/// </summary>
/// <param name="AffectedNames">
/// For a failure about particular skills or talents, their names, in name order: the skills or talents that still
/// need a removed one, or the requested ones that break the rule.
/// </param>
public sealed record CharacterSkillsResult(
    RosterOutcome Outcome,
    CharacterSkillsSummary? Value,
    IReadOnlyList<string> AffectedNames);
