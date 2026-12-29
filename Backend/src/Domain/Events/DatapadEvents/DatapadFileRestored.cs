namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>An administrator brought a removed file back (SPEC-66). It records every value the file has again.</summary>
/// <param name="ParentFolderId">Its folder, or <see langword="null"/> when that is gone or it was at the top.</param>
/// <param name="Title">Its title, with a number when another folder or file took the title meanwhile.</param>
/// <param name="MediaIds">The media the body places that are still in the library.</param>
public sealed record DatapadFileRestored(
    Guid DatapadId,
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    string NormalizedTitle,
    string Body,
    int EncryptionLevel,
    Guid[] MediaIds,
    DateTimeOffset OccurredAtUtc);
