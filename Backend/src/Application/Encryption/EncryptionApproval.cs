namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <param name="Level">The level the helper gave.</param>
public sealed record EncryptionApproval(Guid EncryptionRequestId, int Level);
