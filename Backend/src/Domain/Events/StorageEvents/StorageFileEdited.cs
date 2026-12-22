namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <summary>Records the title and body after an edit.</summary>
/// <param name="MediaIds">The library media the body places, each once, in the order they first appear.</param>
public sealed record StorageFileEdited(
    Guid StorageStreamId,
    Guid FileId,
    string Title,
    string NormalizedTitle,
    string Body,
    Guid[] MediaIds,
    DateTimeOffset OccurredAtUtc);
