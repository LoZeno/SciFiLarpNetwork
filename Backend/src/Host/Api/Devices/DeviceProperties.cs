namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="NetworkIds">Every network on the device's list, including disabled ones.</param>
public sealed record DeviceProperties(Guid DeviceId, string Name, IReadOnlyList<Guid> NetworkIds, long Version);
