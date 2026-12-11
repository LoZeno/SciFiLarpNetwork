namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="RegisteredBy">The user name of the administrator the registration is recorded under.</param>
/// <param name="Networks">Every network on the device's list in screen order, including disabled ones.</param>
public sealed record RegisteredDeviceProperties(
    Guid DeviceId,
    string Name,
    DateTimeOffset RegisteredAtUtc,
    string? RegisteredBy,
    long Version,
    IReadOnlyList<ListedNetworkProperties> Networks);
