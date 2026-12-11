namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>An unused registration code. Its text is never shown again after it was issued.</summary>
/// <param name="IssuedBy">The user name of the administrator who issued the code.</param>
public sealed record RegistrationCodeProperties(
    Guid CodeId,
    string? IssuedBy,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<ListedNetworkProperties> Networks);
