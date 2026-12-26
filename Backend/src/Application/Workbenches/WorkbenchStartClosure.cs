namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="AttemptId">The attempt the closed request had started; <see langword="null"/> when it started none and
/// now never will.</param>
public sealed record WorkbenchStartClosure(WorkbenchAnswerOutcome Outcome, Guid? AttemptId);
