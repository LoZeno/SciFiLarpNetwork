namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>The current tree of a character's Storage, without the files' bodies.</summary>
public sealed record CharacterStorageDetails(
    Guid CharacterId,
    CharacterStorageSummary Storage,
    IReadOnlyList<CharacterStorageFolder> Folders,
    IReadOnlyList<CharacterStorageFile> Files);
