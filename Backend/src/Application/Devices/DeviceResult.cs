namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>The outcome of a device command. <see cref="Value"/> holds the device when the command succeeded.</summary>
public sealed record DeviceResult(DeviceOutcome Outcome, DeviceSummary? Value);
