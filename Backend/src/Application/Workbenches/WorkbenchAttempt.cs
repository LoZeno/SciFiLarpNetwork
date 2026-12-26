namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="SecondsLeft">The rest of the wait by the server's clock, rounded up; 0 when the result can be asked for.</param>
/// <param name="Result">How the attempt ended; <see langword="null"/> until it is completed.</param>
public sealed record WorkbenchAttempt(
    Guid AttemptId,
    DateTimeOffset StartedAtUtc,
    int SecondsLeft,
    WorkbenchResult? Result);
