namespace SciFiLarpNetwork.Management.Api.Devices;

internal sealed record RegistrationCodeProperties(
    Guid CodeId,
    string? IssuedBy,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<ListedNetworkProperties> Networks);
