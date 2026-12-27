using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <param name="Refusal"><see langword="null"/> when the request was done.</param>
/// <param name="Challenge">
/// Set when nothing was refused, except when the target was not protected: it is open then, and there is no challenge.
/// </param>
/// <param name="PlugRefusal">Set only for <see cref="ChallengeRefusal.PlugRefused"/>.</param>
/// <param name="RetryAfter">
/// How long to wait; set only for <see cref="ChallengeRefusal.Cooldown"/> and <see cref="ChallengeRefusal.TooManyStarts"/>.
/// </param>
public sealed record ChallengeAnswer(
    ChallengeRefusal? Refusal,
    HackingChallenge? Challenge = null,
    PlugUseRefusal? PlugRefusal = null,
    TimeSpan? RetryAfter = null)
{
    public static ChallengeAnswer OpenedWithoutChallenge { get; } = new(Refusal: null);
}
