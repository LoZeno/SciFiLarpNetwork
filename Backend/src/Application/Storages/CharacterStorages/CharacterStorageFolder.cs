namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <param name="ParentFolderId">The folder holding it; <see langword="null"/> at the top of the Storage.</param>
/// <param name="InheritedLevel">The level its parent opens at, worked out from the current tree.</param>
/// <param name="IsGate">Whether its own level is higher than <paramref name="InheritedLevel"/>.</param>
/// <param name="ChangedAtUtc">When it was added, edited or renamed; a move or an encryption is no change.</param>
/// <param name="Encryptions">Its encryptions, newest first.</param>
public sealed record CharacterStorageFolder(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    int InheritedLevel,
    bool IsGate,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    IReadOnlyList<CharacterStorageEncryption> Encryptions);
