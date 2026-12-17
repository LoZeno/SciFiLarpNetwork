namespace SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

/// <summary>
/// The salted password verifier of a character's sign-in credentials, keyed by the character id. It is a plain document
/// saved in the same transaction as the character's event, never an event, so the audit trail holds no verifier.
/// Creating credentials again overwrites it and removing them deletes it, so the old ones stop working at once.
/// </summary>
public sealed record CharacterPasswordDocument(
    Guid Id,
    Guid CredentialsId,
    string NormalizedUserName,
    string PasswordHash);
