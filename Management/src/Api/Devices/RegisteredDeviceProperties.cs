namespace SciFiLarpNetwork.Management.Api.Devices;

internal sealed record RegisteredDeviceProperties(
    Guid DeviceId,
    string Name,
    DateTimeOffset RegisteredAtUtc,
    string? RegisteredBy,
    long Version,
    IReadOnlyList<ListedNetworkProperties> Networks);
