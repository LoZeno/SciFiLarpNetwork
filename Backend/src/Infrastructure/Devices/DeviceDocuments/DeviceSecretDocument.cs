namespace SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

/// <summary>
/// The hash of a device's secret, keyed by the device id. It is a plain document saved in the same transaction as the
/// device's events, never an event, so the audit trail holds no hash and unregistering deletes it for good.
/// </summary>
public sealed record DeviceSecretDocument(Guid Id, string SecretHash);
