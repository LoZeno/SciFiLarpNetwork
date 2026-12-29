namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <param name="ExpectedLevelVersion">
/// The <see cref="CharacterStorageDetails.LevelVersion"/> the change is based on.
/// </param>
/// <param name="Level">The new level, up or down, 0 included.</param>
public sealed record StorageLevelChange(long ExpectedLevelVersion, int Level);
