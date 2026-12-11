namespace SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

/// <summary>
/// The hash of a registration code, keyed by the code id. It is a plain document saved in the same transaction as the
/// code's first event, never an event, so the audit trail holds no hash. It is kept after the code is used, cancelled
/// or expired, so a later attempt with the same code is told why it is refused.
/// </summary>
public sealed record RegistrationCodeSecretDocument(Guid Id, string CodeHash);
