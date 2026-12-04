namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <summary>
/// The outcome of a condition command. <see cref="Value"/> holds the resulting state when the command succeeded.
/// </summary>
public sealed record ConditionResult<T>(ConditionOutcome Outcome, T? Value)
    where T : class;
