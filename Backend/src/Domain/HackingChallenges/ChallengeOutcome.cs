namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

public enum ChallengeOutcome
{
    Running,
    Succeeded,
    Failed,

    /// <summary>It was won, but the target was gone or harder by then, so nothing opened.</summary>
    TargetChanged
}
