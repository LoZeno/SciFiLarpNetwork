namespace SciFiLarpNetwork.Management.Api.Storages;

/// <summary>The level and the current folders and files of a character's Storage, without the files' bodies.</summary>
/// <param name="LevelVersion">The version a change of the level is checked against.</param>
internal sealed record CharacterStorageTreeProperties(
    Guid CharacterId,
    CharacterStorageProperties Storage,
    int ProtectionLevel,
    long LevelVersion,
    IReadOnlyList<CharacterStorageFolderProperties> Folders,
    IReadOnlyList<CharacterStorageFileProperties> Files);
