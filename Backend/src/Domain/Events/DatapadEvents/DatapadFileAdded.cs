namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <param name="FileId">The identifier the client chose.</param>
/// <param name="ParentFolderId">The folder holding it; <see langword="null"/> at the top of the datapad.</param>
/// <param name="Body">The Markdown body, stored exactly as typed.</param>
/// <param name="MediaIds">The library media the body places, each once, in the order they first appear.</param>
public sealed record DatapadFileAdded(
    Guid DatapadId,
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    string NormalizedTitle,
    string Body,
    int EncryptionLevel,
    Guid[] MediaIds,
    DateTimeOffset OccurredAtUtc);
