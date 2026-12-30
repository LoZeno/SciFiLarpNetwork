using SciFiLarpNetwork.Backend.Application.Players;

namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>Lets administrators set the protection level of any character's Storage (SPEC-69).</summary>
public interface ICharacterStorageLevelService
{
    /// <summary>
    /// Sets the level. A Storage nobody has used yet is created with its identifier. A level that changed since it was read
    /// answers <see cref="RosterOutcome.StaleVersion"/>.
    /// </summary>
    Task<RosterResult<CharacterStorageDetails>> SetLevelAsync(Guid characterId, Guid networkId, StorageLevelChange change,
        CancellationToken cancellationToken = default);
}
