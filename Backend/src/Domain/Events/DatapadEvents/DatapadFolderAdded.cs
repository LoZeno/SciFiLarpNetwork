namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <param name="FolderId">The identifier the client chose.</param>
/// <param name="ParentFolderId">The folder holding it; <see langword="null"/> at the top of the datapad.</param>
public sealed record DatapadFolderAdded(
    Guid DatapadId,
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset OccurredAtUtc);
