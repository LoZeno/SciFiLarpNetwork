namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="InheritedLevel">The level its parent opens at, worked out from the current tree.</param>
/// <param name="IsGate">Whether its own level is higher than <paramref name="InheritedLevel"/>.</param>
/// <param name="Version">The version an edit, a move or a removal of the folder must be based on.</param>
public sealed record DatapadFolderSummary(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    int InheritedLevel,
    bool IsGate,
    DateTimeOffset CreatedAtUtc,
    long Version);
