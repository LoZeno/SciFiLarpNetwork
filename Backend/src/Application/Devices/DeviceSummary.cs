namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <param name="NetworkIds">Every network on the device's list, including disabled ones, which stay listed but closed.</param>
public sealed record DeviceSummary(Guid DeviceId, string Name, IReadOnlyList<Guid> NetworkIds, long Version);
