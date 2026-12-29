namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="IsLocked">Whether the file needs its own hack; it can then be neither read nor copied.</param>
/// <param name="Level">The level of the lock, only for a hacker who may see it.</param>
/// <param name="Version">The version a delete must be based on; <see langword="null"/> behind a lock, which must not tell of edits.</param>
public sealed record OpenedDatapadFile(
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    bool IsLocked,
    int? Level,
    DateTimeOffset CreatedAtUtc,
    long? Version);
