using Marten;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Reads Storages with query sessions only, so looking at a Storage nobody has used never starts its stream.
/// </summary>
internal sealed class CharacterStorageService(AttributedSessionFactory sessions) : ICharacterStorageService
{
    public async Task<IReadOnlyList<CharacterStorageSummary>?> GetStoragesAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await HeldNetworksAsync(query, characterId, cancellationToken) is not { } held)
        {
            return null;
        }

        var used = (await query.Query<StorageDocument>()
                .Where(storage => storage.CharacterId == characterId)
                .Select(storage => new StorageKeys(storage.StorageId, storage.CharacterId, storage.NetworkId))
                .ToListAsync(cancellationToken))
            .ToDictionary(storage => storage.NetworkId, storage => storage.StorageId);
        Guid[] networkIds = [.. held.Union(used.Keys)];
        var networks = await query.LoadManyAsync<NetworkDocument>(cancellationToken, networkIds);
        return
        [
            .. networks
                .Select(network => ToSummary(network, held, used.TryGetValue(network.Id, out var storageId) ? storageId : null))
                .OrderBy(storage => storage.NetworkName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(storage => storage.NetworkCode, StringComparer.Ordinal)
        ];
    }

    public async Task<CharacterStorageDetails?> GetStorageAsync(Guid characterId, Guid networkId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await LoadAsync(query, characterId, networkId, cancellationToken) is not { } loaded)
        {
            return null;
        }

        var (summary, storage) = loaded;
        var gates = Gates(storage);
        var helpers = await HelpersAsync(query, [
            .. (storage?.Folders ?? []).SelectMany(folder => folder.Encryptions ?? []),
            .. (storage?.Files ?? []).SelectMany(file => file.Encryptions ?? [])
        ], cancellationToken);
        return new CharacterStorageDetails(
            characterId,
            summary,
            storage?.ProtectionLevel ?? 0,
            storage?.LevelVersion ?? 1,
            [.. (storage?.Folders ?? []).Select(folder => ToFolder(folder, gates, helpers))],
            [.. (storage?.Files ?? []).Select(file => ToFile(file, gates, helpers))]);
    }

    public async Task<CharacterStorageFileDetails?> GetFileAsync(Guid characterId, Guid networkId, Guid fileId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await LoadAsync(query, characterId, networkId, cancellationToken) is not { } loaded ||
            StorageTrees.CurrentFile(loaded.Storage, fileId) is not { } file)
        {
            return null;
        }

        var media = file.MediaIds.Length == 0
            ? []
            : (await query.LoadManyAsync<MediaDocument>(cancellationToken, file.MediaIds)).ToDictionary(item => item.Id);
        var administrators = await AdministratorNames.LoadAsync(
            query, media.Values.Select(item => item.UploadedBy), cancellationToken);
        return new CharacterStorageFileDetails(
            characterId,
            networkId,
            ToFile(file, Gates(loaded.Storage),
                await HelpersAsync(query, file.Encryptions ?? [], cancellationToken)),
            file.Body,
            [.. file.MediaIds.Where(media.ContainsKey).Select(id => media[id].ToSummary(administrators))]);
    }

    /// <returns>
    /// <see langword="null"/> when the character does not exist, or neither has the network nor ever used its Storage
    /// there; otherwise the Storage, whose document is <see langword="null"/> while nobody has used it.
    /// </returns>
    private static async Task<(CharacterStorageSummary Summary, StorageDocument? Storage)?> LoadAsync(
        IQuerySession query, Guid characterId, Guid networkId, CancellationToken cancellationToken)
    {
        if (await HeldNetworksAsync(query, characterId, cancellationToken) is not { } held)
        {
            return null;
        }

        var storage = await query.LoadAsync<StorageDocument>(StorageRules.StreamId(characterId, networkId), cancellationToken);
        if (storage is null && !held.Contains(networkId))
        {
            return null;
        }

        return await query.LoadAsync<NetworkDocument>(networkId, cancellationToken) is { } network
            ? (ToSummary(network, held, storage?.StorageId), storage)
            : null;
    }

    private static async Task<IReadOnlySet<Guid>?> HeldNetworksAsync(IQuerySession query, Guid characterId,
        CancellationToken cancellationToken)
    {
        if (await query.LoadAsync<CharacterDocument>(characterId, cancellationToken) is not { } character)
        {
            return null;
        }

        return new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork)
            .Held(await query.LoadDefaultNetworkIdAsync(cancellationToken));
    }

    private static CharacterStorageSummary ToSummary(NetworkDocument network, IReadOnlySet<Guid> held, Guid? storageId) =>
        new(network.Id, network.Name, network.Code, held.Contains(network.Id), storageId);

    private static IReadOnlyDictionary<Guid, ContentNodeGate> Gates(StorageDocument? storage) =>
        ContentTree.Gates(StorageTrees.CurrentNodes(storage), storage?.ProtectionLevel ?? 0);

    private static async Task<IReadOnlyDictionary<Guid, CharacterDocument>> HelpersAsync(IQuerySession query,
        IEnumerable<StoredEncryption> encryptions, CancellationToken cancellationToken)
    {
        Guid[] helperIds = [.. encryptions.Select(encryption => encryption.HelperCharacterId).Distinct()];
        return helperIds.Length == 0
            ? new Dictionary<Guid, CharacterDocument>()
            : (await query.LoadManyAsync<CharacterDocument>(cancellationToken, helperIds)).ToDictionary(helper => helper.Id);
    }

    private static IReadOnlyList<CharacterStorageEncryption> ToHistory(StoredEncryption[]? encryptions,
        IReadOnlyDictionary<Guid, CharacterDocument> helpers) =>
        [
            .. (encryptions ?? []).Reverse().Select(encryption =>
            {
                var helper = helpers.GetValueOrDefault(encryption.HelperCharacterId);
                return new CharacterStorageEncryption(encryption.HelperCharacterId, helper?.Number, helper?.Name,
                    encryption.Level, encryption.EncryptedAtUtc);
            })
        ];

    private static CharacterStorageFolder ToFolder(StoredStorageFolder folder,
        IReadOnlyDictionary<Guid, ContentNodeGate> gates, IReadOnlyDictionary<Guid, CharacterDocument> helpers)
    {
        var gate = GateOf(gates, folder.Id, folder.EncryptionLevel);
        return new CharacterStorageFolder(folder.Id, folder.ParentFolderId, folder.Name, folder.EncryptionLevel,
            gate.InheritedLevel, gate.IsGate, folder.CreatedAtUtc, folder.ChangedAtUtc,
            ToHistory(folder.Encryptions, helpers));
    }

    private static CharacterStorageFile ToFile(StoredStorageFile file, IReadOnlyDictionary<Guid, ContentNodeGate> gates,
        IReadOnlyDictionary<Guid, CharacterDocument> helpers)
    {
        var gate = GateOf(gates, file.Id, file.EncryptionLevel);
        return new CharacterStorageFile(file.Id, file.ParentFolderId, file.Title, file.EncryptionLevel,
            gate.InheritedLevel, gate.IsGate, file.CreatedAtUtc, file.ChangedAtUtc,
            ToHistory(file.Encryptions, helpers));
    }

    /// <summary>The tree rules keep every current node reachable from the top; this fallback is never expected.</summary>
    private static ContentNodeGate GateOf(IReadOnlyDictionary<Guid, ContentNodeGate> gates, Guid nodeId, int level) =>
        gates.TryGetValue(nodeId, out var gate) ? gate : new ContentNodeGate(nodeId, 0, level > 0);
}
