namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;

/// <summary>
/// The hash of the current access code of one character at one event, keyed by the access-code stream id. It is a plain
/// document saved in the same transaction as the stream's event, never an event, so the audit trail holds no hash.
/// Printing a new card overwrites it, so the previous code stops working at once.
/// </summary>
public sealed record AccessCodeSecretDocument(Guid Id, string CodeHash);
