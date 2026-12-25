namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <summary>
/// The outcome of a condition command. <see cref="Value"/> holds the resulting state when the command succeeded.
/// </summary>
/// <param name="SampleCodeHolder">
/// The refused code and the condition that has it; set only for <see cref="ConditionOutcome.SampleCodeAlreadyUsed"/>.
/// </param>
public sealed record ConditionResult<T>(ConditionOutcome Outcome, T? Value, SampleCodeHolder? SampleCodeHolder = null)
    where T : class;
