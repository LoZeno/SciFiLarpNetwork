namespace SciFiLarpNetwork.Management.Api.Storages;

/// <summary>The current folders and files of a character's Storage, without the files' bodies.</summary>
internal sealed record CharacterStorageTreeProperties(
    Guid CharacterId,
    CharacterStorageProperties Storage,
    IReadOnlyList<CharacterStorageFolderProperties> Folders,
    IReadOnlyList<CharacterStorageFileProperties> Files);
