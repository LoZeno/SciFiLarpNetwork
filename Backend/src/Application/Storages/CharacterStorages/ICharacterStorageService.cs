namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>
/// Reads any character's Storages for administrators (SPEC-39), with every folder and file, whatever its level.
/// Reading never writes: a Storage nobody has used shows as empty and is given no identifier.
/// </summary>
public interface ICharacterStorageService
{
    /// <summary>
    /// The open Storage of each network the character has, and the closed Storage of each network it lost while its
    /// Storage was in use, ordered by network name.
    /// </summary>
    /// <returns><see langword="null"/> when the character does not exist.</returns>
    Task<IReadOnlyList<CharacterStorageSummary>?> GetStoragesAsync(Guid characterId,
        CancellationToken cancellationToken = default);

    /// <returns><see langword="null"/> when the character, or its Storage on the network, does not exist.</returns>
    Task<CharacterStorageDetails?> GetStorageAsync(Guid characterId, Guid networkId,
        CancellationToken cancellationToken = default);

    /// <returns><see langword="null"/> when the character, the Storage, or a current file with that identifier does not exist.</returns>
    Task<CharacterStorageFileDetails?> GetFileAsync(Guid characterId, Guid networkId, Guid fileId,
        CancellationToken cancellationToken = default);
}
