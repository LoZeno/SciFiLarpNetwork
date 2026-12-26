namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="Level">The level the helper gave; a repeated approval answers the first one.</param>
public sealed record EncryptionApprovalProperties(Guid EncryptionRequestId, int Level);
