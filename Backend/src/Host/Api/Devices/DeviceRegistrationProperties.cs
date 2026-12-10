namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="Device">The device this browser is registered as, or <see langword="null"/> for a new device.</param>
/// <param name="DefaultNetworkName">The default network's name, or <see langword="null"/> when no enabled network is
/// the default.</param>
public sealed record DeviceRegistrationProperties(DeviceProperties? Device, string? DefaultNetworkName);
