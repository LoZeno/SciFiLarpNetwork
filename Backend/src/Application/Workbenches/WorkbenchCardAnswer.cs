namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="Card">Set only when <paramref name="Outcome"/> is <see cref="WorkbenchAnswerOutcome.Succeeded"/>.</param>
public sealed record WorkbenchCardAnswer(WorkbenchAnswerOutcome Outcome, WorkbenchCard? Card);
