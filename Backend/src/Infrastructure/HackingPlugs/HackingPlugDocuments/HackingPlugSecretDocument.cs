namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

/// <summary>
/// The hash of a plug's current code, keyed by the plug id. It is a plain document saved in the same transaction as the
/// plug's event, never an event, so the audit trail holds no hash. Regenerating the code overwrites it, so the previous
/// code stops working at once.
/// </summary>
public sealed record HackingPlugSecretDocument(Guid Id, string CodeHash);
