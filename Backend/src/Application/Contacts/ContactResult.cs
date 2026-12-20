namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>The outcome of a contact request. <see cref="Value"/> is set only when it succeeded.</summary>
public sealed record ContactResult<T>(ContactOutcome Outcome, T? Value)
    where T : class;
