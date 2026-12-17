namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;

/// <summary>A live character session; ending it deletes the document.</summary>
/// <param name="TokenHash">The SHA-256 hash of the session token.</param>
/// <param name="AccessCodeId">The card the session was opened with; <see langword="null"/> for credentials.</param>
/// <param name="CredentialsId">The credentials the session was opened with; <see langword="null"/> for a card.</param>
public sealed record CharacterSessionDocument(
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
