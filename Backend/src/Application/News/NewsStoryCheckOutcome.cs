namespace SciFiLarpNetwork.Backend.Application.News;

public enum NewsStoryCheckOutcome
{
    /// <summary>The story is planted, and is now flagged for every reader.</summary>
    ProvenFake,

    /// <summary>The story was not planted, or by a hacker who is too good. A player must not learn which.</summary>
    NoProof,

    /// <summary>The story is not active now on the reader's network.</summary>
    NotActive,

    /// <summary>The character has no Access Cybersecurity.</summary>
    NotAllowed
}
