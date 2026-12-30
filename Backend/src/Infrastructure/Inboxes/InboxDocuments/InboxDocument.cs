using SciFiLarpNetwork.Backend.Application.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;

/// <param name="NetworkName">The network and the inbox name together; unique, so a name is used once per network.</param>
public sealed record InboxDocument(
    Guid Id,
    Guid CharacterId,
    Guid NetworkId,
    string Name,
    string NetworkName,
    bool IsOpen)
{
    /// <summary>The level of the whole inbox (SPEC-69). Closing the inbox keeps it.</summary>
    public int ProtectionLevel { get; init; }

    /// <summary>The stream version of the last change of <see cref="ProtectionLevel"/>, or of the first event.</summary>
    public long LevelVersion { get; init; } = 1;

    /// <summary>
    /// The stream version of the last change that raised <see cref="ProtectionLevel"/>, or 0. It closes the node to a hacker
    /// who opened it before.
    /// </summary>
    public long LevelRaisedVersion { get; init; }

    /// <summary>The inbox stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    public EncryptionComparison CompareEncryption(int level) => new(LevelVersion, ProtectionLevel, level);

    public static string NetworkNameKey(Guid networkId, string name) => $"{networkId:N}/{name}";
}
