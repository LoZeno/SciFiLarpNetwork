using SciFiLarpNetwork.Backend.Application.Players.Refusals;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>
/// The outcome of saving a character's talents and skills. <see cref="Value"/> holds the saved state when the
/// command succeeded.
/// </summary>
/// <param name="Affected">
/// For a failure about particular skills or talents, those entries, in name order: the skills or talents that still
/// need a removed one, or the requested ones that break the rule.
/// </param>
public sealed record CharacterSkillsResult(
    RosterOutcome Outcome,
    CharacterSkillsSummary? Value,
    IReadOnlyList<AffectedEntry> Affected)
{
    public IReadOnlyList<string> AffectedNames => [.. Affected.Select(entry => entry.Name)];
}
