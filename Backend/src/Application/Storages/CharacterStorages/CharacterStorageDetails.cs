namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>The current tree of a character's Storage, without the files' bodies.</summary>
/// <param name="ProtectionLevel">The level of the Storage itself; 0 while nobody has used it.</param>
/// <param name="LevelVersion">What a change of that level must be based on.</param>
public sealed record CharacterStorageDetails(
    Guid CharacterId,
    CharacterStorageSummary Storage,
    int ProtectionLevel,
    long LevelVersion,
    IReadOnlyList<CharacterStorageFolder> Folders,
    IReadOnlyList<CharacterStorageFile> Files);
