namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A live hacking session; ending it deletes the document.</summary>
/// <param name="TokenHash">The SHA-256 hash of the session token.</param>
public sealed record HackingSessionDocument(
    Guid Id,
    string TokenHash,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid EventId,
    Guid? AccessCodeId,
    long? AccessCodeVersion,
    Guid? CredentialsId,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc);
