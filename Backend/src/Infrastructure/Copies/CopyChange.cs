namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>The copy after a deactivation or reactivation, or why it did not change. Exactly one member is set.</summary>
internal sealed record CopyChange<TSummary>(TSummary? Copy, CopyOutcome? Failure)
    where TSummary : class;
