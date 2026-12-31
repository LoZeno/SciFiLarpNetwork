namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

public enum ChallengeOutcome
{
    Running,
    Succeeded,
    Failed,

    /// <summary>It was won, but the target was gone or harder by then, so nothing opened.</summary>
    TargetChanged,

    /// <summary>It was won, but somebody else had found the last thing by then (SPEC-70).</summary>
    NothingLeft
}
