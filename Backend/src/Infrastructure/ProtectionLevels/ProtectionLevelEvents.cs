using Marten;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;

/// <summary>
/// Builds the events that give an inbox or a Storage a level (SPEC-69), with the address and the character's name as they
/// are now, because the hacking log keeps them.
/// </summary>
internal static class ProtectionLevelEvents
{
    extension(IQuerySession session)
    {
        /// <param name="help"><see langword="null"/> when a game master sets the level.</param>
        public async Task<StorageProtectionLevelChanged> StorageLevelChangedAsync(StorageDocument storage, int level,
            LevelHelp? help, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var character = await session.LoadAsync<CharacterDocument>(storage.CharacterId, cancellationToken)
                ?? throw new InvalidOperationException("A Storage belongs to a character.");
            return new StorageProtectionLevelChanged(storage.Id, storage.StorageId, storage.NetworkId,
                await session.TargetNameAsync(storage.StorageId.ToString("D"), storage.NetworkId, character.Name,
                    cancellationToken),
                storage.ProtectionLevel, level, help?.HelperCharacterId, help?.EncryptionRequestId, now);
        }

        /// <param name="help"><see langword="null"/> when a game master sets the level.</param>
        public async Task<InboxProtectionLevelChanged> InboxLevelChangedAsync(InboxDocument inbox, string characterName,
            int level, LevelHelp? help, DateTimeOffset now, CancellationToken cancellationToken) =>
            new(inbox.Id, inbox.NetworkId,
                await session.TargetNameAsync(inbox.Name, inbox.NetworkId, characterName, cancellationToken),
                inbox.ProtectionLevel, level, help?.HelperCharacterId, help?.EncryptionRequestId, now);

        private async Task<string> TargetNameAsync(string name, Guid networkId, string characterName,
            CancellationToken cancellationToken)
        {
            var network = await session.LoadAsync<NetworkDocument>(networkId, cancellationToken)
                ?? throw new InvalidOperationException("An inbox or a Storage belongs to a network.");
            return $"{InboxAddresses.Format(name, network.Code)} ({characterName})";
        }
    }
}
