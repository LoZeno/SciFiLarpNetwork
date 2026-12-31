using SciFiLarpNetwork.Backend.Application.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>What a target is now: its name in the hacking log and how hard it is.</summary>
/// <param name="Name">
/// What game masters know the target by, for the hacking log: a name, an inbox address with its character, or a headline.
/// The log keeps it as it is given, so it must never hold a code, a message title, or the body of a message, file or story.
/// A message is named by its inbox, its other party and its time.
/// </param>
/// <param name="Bonus">
/// What the feature adds for this try. A feature whose bonus does not count on an unprotected target gives 0 for level 0.
/// </param>
/// <param name="DatapadId">The datapad the target is, or is in, when there is one.</param>
/// <param name="Version">
/// The version this was read from, for a feature that must tell later changes of the target from earlier ones.
/// </param>
/// <param name="CooldownId">
/// What a failure makes the character wait for, when several targets of this kind share one cooldown; otherwise each target
/// has its own.
/// </param>
/// <param name="Refusal">
/// Why the target is there but gives nothing to this character now, as when all that tracking can find was found. No
/// challenge starts then, and one that is won opens nothing.
/// </param>
public sealed record ChallengeTargetState(
    string Name, int Level, int Bonus = 0, Guid? DatapadId = null, long Version = 0, Guid? CooldownId = null,
    ChallengeRefusal? Refusal = null)
{
    /// <summary>The part of <see cref="Bonus"/> that a bridge adds (SPEC-50). The challenge sets it, never the feature.</summary>
    public int RemoteBonus { get; init; }

    /// <summary>
    /// Whether a network is already open to this character. Its level does not tell, because a network without protection is
    /// still closed to a hacker who comes through a bridge.
    /// </summary>
    public bool IsOpen { get; init; }
}
