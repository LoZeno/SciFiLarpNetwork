namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <summary>The outcome of an event print command. <see cref="Value"/> holds the result when it succeeded.</summary>
public sealed record EventPrintResult<T>(EventPrintOutcome Outcome, T? Value)
    where T : class;
