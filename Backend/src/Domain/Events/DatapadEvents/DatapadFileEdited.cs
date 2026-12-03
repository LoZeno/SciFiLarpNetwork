namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>Records every value of a file after an edit; a new <paramref name="ParentFolderId"/> moves it.</summary>
public sealed record DatapadFileEdited(
    Guid DatapadId,
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    string NormalizedTitle,
    string Body,
    int EncryptionLevel,
    Guid[] MediaIds,
    DateTimeOffset OccurredAtUtc);
