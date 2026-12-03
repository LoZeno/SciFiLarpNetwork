namespace SciFiLarpNetwork.Management.Api.Datapads;

/// <param name="InheritedLevel">The level the folders above open at; the datapad's hacking difficulty at the top.</param>
/// <param name="IsGate">Whether its own level is higher than <paramref name="InheritedLevel"/>, so it needs its own hack.</param>
/// <param name="Version">The version of the folder's last change, which an edit or removal is based on.</param>
internal sealed record DatapadFolderProperties(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    int InheritedLevel,
    bool IsGate,
    DateTimeOffset CreatedAtUtc,
    long Version);
