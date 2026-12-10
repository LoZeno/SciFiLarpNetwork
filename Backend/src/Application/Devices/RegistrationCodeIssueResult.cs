namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>The outcome of issuing a registration code. <see cref="Value"/> is set when the code was issued.</summary>
public sealed record RegistrationCodeIssueResult(DeviceOutcome Outcome, RegistrationCodeIssue? Value);
