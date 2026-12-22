using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <param name="ParentFolderId">The folder holding it; <see langword="null"/> at the top of the Storage.</param>
/// <param name="Body">The Markdown body, stored exactly as written or copied.</param>
/// <param name="MediaIds">The library media the body places, each once, in the order they first appear.</param>
/// <param name="CopiedFrom">What the file was copied from; <see langword="null"/> for a file the player wrote.</param>
public sealed record StorageFileAdded(
    Guid StorageStreamId,
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    string NormalizedTitle,
    string Body,
    Guid[] MediaIds,
    StorageCopySource? CopiedFrom,
    DateTimeOffset OccurredAtUtc);
