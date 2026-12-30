using Marten;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption;

/// <summary>Reads what a request covers now, which its game's time is worked out from (SPEC-73).</summary>
internal static class EncryptionScopes
{
    extension(IQuerySession session)
    {
        /// <returns><see langword="null"/> when the item or the inbox is gone, or the folder it moves into is no longer encrypted.</returns>
        public async Task<EncryptionGame?> LoadGameAsync(EncryptionRequestDocument request, HackingSettings settings,
            CancellationToken cancellationToken)
        {
            switch (request)
            {
                case { ItemKind: EncryptedItemKind.Message }:
                    return new EncryptionGame(settings, EncryptionScope.OneItem(level: 0));
                case { ItemKind: EncryptedItemKind.Inbox, InboxId: { } inboxId }:
                    var inbox = await session.LoadInboxScopeAsync(inboxId, cancellationToken);
                    return inbox is null ? null : new EncryptionGame(settings, inbox);
                case { ItemId: { } itemId }:
                    var storage = await session.LoadAsync<StorageDocument>(
                        StorageRules.StreamId(request.OwnerCharacterId, request.NetworkId), cancellationToken);
                    return StorageTrees.VersionOf(storage, request.ItemKind, itemId) is null
                        ? null
                        : StorageGame(storage!, itemId, request.DestinationFolderId, settings);
                default:
                    return null;
            }
        }

        /// <summary>Counts received, sent and hidden messages, because hackers can reach all of them.</summary>
        private async Task<EncryptionScope?> LoadInboxScopeAsync(Guid inboxId, CancellationToken cancellationToken)
        {
            if (await session.LoadAsync<InboxDocument>(inboxId, cancellationToken) is not { } inbox)
            {
                return null;
            }

            var entries = await session.Query<MailboxEntryDocument>()
                .Where(entry => entry.InboxId == inboxId)
                .Select(entry => entry.MessageId)
                .ToListAsync(cancellationToken);
            Guid[] messageIds = [.. entries.Distinct()];
            var levels = await session.Query<MessageDocument>()
                .Where(message => message.Id.IsOneOf(messageIds))
                .Select(message => message.EncryptionLevel)
                .ToListAsync(cancellationToken);
            return EncryptionScope.Whole(inbox.ProtectionLevel,
                levels.Select(level => Math.Max(level, inbox.ProtectionLevel)));
        }
    }

    private static EncryptionGame? StorageGame(StorageDocument storage, Guid itemId, Guid? destinationFolderId,
        HackingSettings settings)
    {
        var scope = StorageTrees.ScopeOf(storage, itemId);
        if (destinationFolderId is not { } folderId)
        {
            return new EncryptionGame(settings, scope);
        }

        return StorageTrees.IsEncryptedFolder(storage, folderId)
            ? new EncryptionGame(settings, scope, StorageTrees.EffectiveLevels(storage)[folderId])
            : null;
    }
}
