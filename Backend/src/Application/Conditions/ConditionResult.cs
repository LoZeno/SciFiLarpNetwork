namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <summary>
/// The outcome of a condition command. <see cref="Value"/> holds the resulting state when the command succeeded.
/// </summary>
/// <param name="SampleCodeHolder">
/// The name of the condition that has the refused code; set only for <see cref="ConditionOutcome.SampleCodeAlreadyUsed"/>.
/// </param>
public sealed record ConditionResult<T>(ConditionOutcome Outcome, T? Value, string? SampleCodeHolder = null)
    where T : class;
