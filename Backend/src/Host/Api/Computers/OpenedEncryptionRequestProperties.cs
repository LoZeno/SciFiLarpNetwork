using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>What a helper is told about a request: never the content, nor whose character it is.</summary>
/// <param name="OwnerInboxName">The owner's inbox on this network; <see langword="null"/> when they have none.</param>
/// <param name="HighestLevel">The helper's own level, the highest they can give.</param>
/// <param name="MaxKeystrokesPerSecond">How many keys the minigame takes each second.</param>
/// <param name="EncryptionSecondsPerLevel">How long the minigame takes at least for each level.</param>
public sealed record OpenedEncryptionRequestProperties(
    Guid EncryptionRequestId,
    EncryptedItemKind ItemKind,
    string? OwnerInboxName,
    int HighestLevel,
    int MaxKeystrokesPerSecond,
    int EncryptionSecondsPerLevel);
