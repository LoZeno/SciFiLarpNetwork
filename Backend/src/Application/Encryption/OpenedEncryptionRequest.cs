using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>An encryption request as a helper sees it. It never holds the content or the owner's character.</summary>
/// <param name="OwnerInboxName">The owner's inbox on the network; <see langword="null"/> when they have none there.</param>
/// <param name="Level">The level the helper would give.</param>
public sealed record OpenedEncryptionRequest(
    Guid EncryptionRequestId,
    EncryptedItemKind ItemKind,
    string? OwnerInboxName,
    int Level);
