namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>Records every value of a folder after an edit; a new <paramref name="ParentFolderId"/> moves it.</summary>
public sealed record DatapadFolderEdited(
    Guid DatapadId,
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset OccurredAtUtc);
