namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="Attempt">Set only when <paramref name="Outcome"/> is <see cref="WorkbenchAnswerOutcome.Succeeded"/>.</param>
/// <param name="UsedUpCardIds">The used-up cards of the mix; empty unless <paramref name="Outcome"/> is
/// <see cref="WorkbenchAnswerOutcome.BenchCardsUsedUp"/>.</param>
/// <param name="RetryAfter">How long to wait; set only for <see cref="WorkbenchAnswerOutcome.TooManyStarts"/>.</param>
public sealed record WorkbenchAttemptAnswer(
    WorkbenchAnswerOutcome Outcome,
    WorkbenchAttempt? Attempt,
    IReadOnlyList<Guid> UsedUpCardIds,
    TimeSpan? RetryAfter = null)
{
    public static WorkbenchAttemptAnswer Of(WorkbenchAttempt attempt) => new(WorkbenchAnswerOutcome.Succeeded, attempt, []);

    public static WorkbenchAttemptAnswer Refused(WorkbenchAnswerOutcome outcome) => new(outcome, null, []);

    public static WorkbenchAttemptAnswer UsedUp(IReadOnlyList<Guid> cardIds) =>
        new(WorkbenchAnswerOutcome.BenchCardsUsedUp, null, cardIds);
}
