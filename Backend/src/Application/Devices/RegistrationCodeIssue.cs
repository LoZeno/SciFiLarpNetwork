namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <param name="Code">The code text in two groups of four, such as <c>ABCD-EFGH</c>; it is shown once.</param>
public sealed record RegistrationCodeIssue(
    Guid CodeId,
    string Code,
    IReadOnlyList<Guid> NetworkIds,
    DateTimeOffset ExpiresAtUtc);
