namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>The outcome of registering a device. <see cref="Value"/> is set when the registration succeeded.</summary>
public sealed record DeviceRegistrationResult(DeviceOutcome Outcome, DeviceRegistration? Value);
