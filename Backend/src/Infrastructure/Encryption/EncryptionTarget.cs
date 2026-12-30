using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption;

/// <summary>What a new encryption request is for.</summary>
/// <param name="ItemId">The folder, the file or the Storage itself.</param>
/// <param name="InboxId">The inbox itself, or the one a message is sent from.</param>
/// <param name="DestinationFolderId">The encrypted folder to move the item into.</param>
internal sealed record EncryptionTarget(
    EncryptionOwner Owner,
    EncryptedItemKind ItemKind,
    Guid? ItemId = null,
    Guid? InboxId = null,
    Guid? DestinationFolderId = null);
