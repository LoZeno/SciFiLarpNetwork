using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>An encryption request as a helper sees it. It never holds the content or the owner's character.</summary>
/// <param name="OwnerInboxName">The owner's inbox on the network; <see langword="null"/> when they have none there.</param>
/// <param name="HighestLevel">The helper's own level, the highest they can give.</param>
/// <param name="MaxKeystrokesPerSecond">The keystroke cap of the minigame.</param>
/// <param name="EncryptionSecondsPerLevel">How long the minigame takes at least for each level.</param>
public sealed record OpenedEncryptionRequest(
    Guid EncryptionRequestId,
    EncryptedItemKind ItemKind,
    string? OwnerInboxName,
    int HighestLevel,
    int MaxKeystrokesPerSecond,
    int EncryptionSecondsPerLevel);
