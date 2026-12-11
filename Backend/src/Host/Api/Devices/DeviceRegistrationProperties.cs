namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="Device">The device this browser is registered as, or <see langword="null"/> for a new device.</param>
public sealed record DeviceRegistrationProperties(DeviceProperties? Device);
