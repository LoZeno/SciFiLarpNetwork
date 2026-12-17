using SciFiLarpNetwork.Backend.Application.Players.Refusals;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>
/// The outcome of a player, character, or stat command. <see cref="Value"/> holds the resulting state when the
/// command succeeded.
/// </summary>
/// <param name="Affected">
/// For a character change blocked by its talents or skills, the talents or skills in the way, in name order.
/// </param>
public sealed record RosterResult<T>(RosterOutcome Outcome, T? Value, IReadOnlyList<AffectedEntry>? Affected = null)
    where T : class
{
    public IReadOnlyList<string>? AffectedNames => Affected?.Select(entry => entry.Name).ToArray();
}
