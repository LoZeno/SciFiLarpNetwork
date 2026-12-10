namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <param name="Secret">The new device secret, to hand to the device once; the server keeps only its hash.</param>
public sealed record DeviceRegistration(DeviceSummary Device, string Secret);
