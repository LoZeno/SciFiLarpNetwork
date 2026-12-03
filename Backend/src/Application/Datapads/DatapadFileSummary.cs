namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="InheritedLevel">The level its parent opens at, worked out from the current tree.</param>
/// <param name="IsGate">Whether its own level is higher than <paramref name="InheritedLevel"/>.</param>
/// <param name="Version">The version an edit, a move or a removal of the file must be based on.</param>
public sealed record DatapadFileSummary(
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    int EncryptionLevel,
    int InheritedLevel,
    bool IsGate,
    DateTimeOffset CreatedAtUtc,
    long Version);
