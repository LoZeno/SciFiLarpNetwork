namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <param name="NetworkIds">Every network on the device's list, including disabled ones.</param>
/// <param name="RegisteredBy">The user name of the administrator the registration is recorded under, or the recorded
/// actor when the account no longer exists.</param>
public sealed record RegisteredDevice(
    Guid DeviceId,
    string Name,
    IReadOnlyList<Guid> NetworkIds,
    DateTimeOffset RegisteredAtUtc,
    string? RegisteredBy,
    long Version);
