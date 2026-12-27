namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

/// <summary>
/// The hash of a plug's current code, keyed by the plug id; a plug whose card was never printed has none. It is a plain
/// document saved in the same transaction as the plug's event, never an event, so the audit trail holds no hash. Printing
/// the card again overwrites it, so the previous code stops working at once.
/// </summary>
public sealed record HackingPlugSecretDocument(Guid Id, string CodeHash);
