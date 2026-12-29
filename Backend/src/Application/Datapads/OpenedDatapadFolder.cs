namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="IsLocked">Whether the folder needs its own hack; what it holds is then left out.</param>
/// <param name="Level">The level of the lock, only for a hacker who may see it.</param>
/// <param name="Version">The version a delete must be based on; <see langword="null"/> behind a lock, which must not tell of edits.</param>
public sealed record OpenedDatapadFolder(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    bool IsLocked,
    int? Level,
    DateTimeOffset CreatedAtUtc,
    long? Version);
