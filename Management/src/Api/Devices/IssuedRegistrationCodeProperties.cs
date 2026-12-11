namespace SciFiLarpNetwork.Management.Api.Devices;

/// <summary>A code just issued; the only time the server returns the code itself.</summary>
internal sealed record IssuedRegistrationCodeProperties(
    Guid CodeId,
    string Code,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<ListedNetworkProperties> Networks);
