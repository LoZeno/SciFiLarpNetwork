namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A live hacking session; ending it deletes the document.</summary>
/// <param name="TokenHash">The SHA-256 hash of the session token; <see langword="null"/> for a remote breach.</param>
public sealed record HackingSessionDocument(
    Guid Id,
    string? TokenHash,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid EventId,
    Guid? AccessCodeId,
    long? AccessCodeVersion,
    Guid? CredentialsId,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc)
{
    /// <summary>The character session that a remote breach belongs to (SPEC-50); otherwise <see langword="null"/>.</summary>
    public Guid? CharacterSessionId { get; init; }
}
