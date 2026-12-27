using SciFiLarpNetwork.Backend.Application.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>What came of one try to start a challenge: a challenge to read, or the answer itself.</summary>
/// <param name="StartedId">The challenge that was started, now or by an earlier copy of the request.</param>
internal sealed record StartAttempt(Guid? StartedId, ChallengeAnswer? Answer)
{
    public static StartAttempt OpenedWithoutChallenge { get; } = new(null, ChallengeAnswer.OpenedWithoutChallenge);

    public static StartAttempt Started(Guid challengeId) => new(challengeId, null);

    public static StartAttempt Refused(ChallengeRefusal refusal, TimeSpan? retryAfter = null) =>
        new(null, new ChallengeAnswer(refusal, RetryAfter: retryAfter));
}
