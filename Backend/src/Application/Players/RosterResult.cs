namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>
/// The outcome of a player, character, or stat command. <see cref="Value"/> holds the resulting state when the
/// command succeeded.
/// </summary>
/// <param name="AffectedNames">
/// For a character change blocked by its talents or skills, the names of the talents or skills in the way.
/// </param>
public sealed record RosterResult<T>(RosterOutcome Outcome, T? Value, IReadOnlyList<string>? AffectedNames = null)
    where T : class;
