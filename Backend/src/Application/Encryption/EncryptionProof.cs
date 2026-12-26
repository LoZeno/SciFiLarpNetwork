namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>The approved request an owner confirms an encryption with. The level always comes from the request.</summary>
/// <param name="OwnerSessionId">The owner's character session, from the session itself, never from the request.</param>
public sealed record EncryptionProof(Guid EncryptionRequestId, Guid OwnerSessionId);
