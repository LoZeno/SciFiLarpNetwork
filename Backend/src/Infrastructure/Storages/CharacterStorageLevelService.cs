using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// The level is checked against the version of its own last change, so a player who edits files meanwhile never makes the
/// game master's change stale.
/// </summary>
internal sealed class CharacterStorageLevelService(
    AttributedSessionFactory sessions,
    StorageChanges changes,
    ICharacterStorageService storages,
    TimeProvider timeProvider) : ICharacterStorageLevelService
{
    private const int Attempts = 5;

    public async Task<RosterResult<CharacterStorageDetails>> SetLevelAsync(Guid characterId, Guid networkId,
        StorageLevelChange change, CancellationToken cancellationToken = default)
    {
        if (!NodeProtection.IsValidLevel(change.Level))
        {
            return RosterResult<CharacterStorageDetails>.Failure(RosterOutcome.InvalidProtectionLevel);
        }

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await storages.GetStorageAsync(characterId, networkId, cancellationToken) is not { } shown)
            {
                return RosterResult<CharacterStorageDetails>.Failure(RosterOutcome.NotFound);
            }

            if (shown.LevelVersion != change.ExpectedLevelVersion)
            {
                return RosterResult<CharacterStorageDetails>.Failure(RosterOutcome.StaleVersion);
            }

            if (shown.ProtectionLevel == change.Level)
            {
                return RosterResult<CharacterStorageDetails>.Success(shown);
            }

            if (await TrySetAsync(new StorageOwner(characterId, networkId), change, cancellationToken))
            {
                return RosterResult<CharacterStorageDetails>.Success(
                    (await storages.GetStorageAsync(characterId, networkId, cancellationToken))!);
            }
        }

        return RosterResult<CharacterStorageDetails>.Failure(RosterOutcome.ConcurrentChange);
    }

    /// <returns><see langword="false"/> when the Storage changed since it was read; nothing was written then.</returns>
    private async Task<bool> TrySetAsync(StorageOwner owner, StorageLevelChange change, CancellationToken cancellationToken)
    {
        var streamId = StorageRules.StreamId(owner.CharacterId, owner.NetworkId);
        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<StorageDocument>(streamId, cancellationToken) is null)
        {
            var created = changes.Created(owner, streamId);
            var unused = new StorageDocument(streamId, created.StorageId, owner.CharacterId, owner.NetworkId, [], [], [],
                CurrentItemCount: 0, [], []);
            session.Events.StartStream<StorageDocument>(streamId, created, await session.StorageLevelChangedAsync(unused,
                change.Level, help: null, timeProvider.GetUtcNow(), cancellationToken));
            return await session.TrySaveFirstAsync(cancellationToken);
        }

        var stream = await session.Events.FetchForWriting<StorageDocument>(streamId, cancellationToken);
        var storage = stream.Aggregate!;
        if (storage.LevelVersion != change.ExpectedLevelVersion)
        {
            return false;
        }

        stream.AppendOne(await session.StorageLevelChangedAsync(storage, change.Level, help: null,
            timeProvider.GetUtcNow(), cancellationToken));
        return await session.TrySaveChangesAsync(cancellationToken);
    }
}
