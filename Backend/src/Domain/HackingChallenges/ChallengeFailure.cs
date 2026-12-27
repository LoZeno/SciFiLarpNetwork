namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

public enum ChallengeFailure
{
    GivenUp,
    OutOfTime,

    /// <summary>The session the challenge was played in ended.</summary>
    SessionEnded
}
