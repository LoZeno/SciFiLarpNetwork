namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="Code">The code text in two groups of four, such as <c>ABCD-EFGH</c>; this is the only time it is sent.</param>
public sealed record IssuedRegistrationCodeProperties(
    Guid CodeId,
    string Code,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<ListedNetworkProperties> Networks);
