namespace SciFiLarpNetwork.Management.Api.Storages;

/// <param name="InheritedLevel">The level the folders above open at; 0 at the top of the Storage.</param>
/// <param name="IsGate">Whether its own level is higher than <paramref name="InheritedLevel"/>, so it needs its own hack.</param>
/// <param name="Encryptions">Every encryption, newest first.</param>
internal sealed record CharacterStorageFolderProperties(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    int InheritedLevel,
    bool IsGate,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    IReadOnlyList<CharacterStorageEncryptionProperties>? Encryptions = null);
