namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;

/// <summary>A live character session; ending it deletes the document.</summary>
/// <param name="TokenHash">The SHA-256 hash of the session token.</param>
public sealed record CharacterSessionDocument(
    Guid Id,
    string TokenHash,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid EventId,
    Guid AccessCodeId,
    long AccessCodeVersion,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc);
