namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <param name="IssuedBy">The user name of the administrator who issued the code, or the recorded actor when the
/// account no longer exists.</param>
public sealed record RegistrationCodeSummary(
    Guid CodeId,
    IReadOnlyList<Guid> NetworkIds,
    string? IssuedBy,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc);
