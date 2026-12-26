namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>
/// Whose encryption request. The caller takes all three from the character session, never from the request; a session is
/// on one device, so it binds the request to that device too.
/// </summary>
public sealed record EncryptionOwner(Guid CharacterId, Guid NetworkId, Guid SessionId);
