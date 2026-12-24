namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="IsLocked">Whether the folder needs its own hack; what it holds is then left out.</param>
public sealed record OpenedDatapadFolder(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    bool IsLocked,
    DateTimeOffset CreatedAtUtc);
