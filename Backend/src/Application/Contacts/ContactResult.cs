namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>
/// The outcome of a contact request. <see cref="Value"/> is set only when it succeeded, and for
/// <see cref="ContactOutcome.LinkableContactExists"/>, where it names the contact that can be linked.
/// </summary>
public sealed record ContactResult<T>(ContactOutcome Outcome, T? Value)
    where T : class;
