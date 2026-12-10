using SciFiLarpNetwork.Backend.Application.Networks;

namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <param name="Network">The opened network when <paramref name="Status"/> is <see cref="DeviceNetworkStatus.Allowed"/>.</param>
public sealed record DeviceNetworkAccess(DeviceNetworkStatus Status, DeviceSummary? Device, NetworkSummary? Network);
