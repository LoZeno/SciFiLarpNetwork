namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="IsLocked">Whether the file needs its own hack; it can then be neither read nor copied.</param>
public sealed record OpenedDatapadFile(
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    bool IsLocked,
    DateTimeOffset CreatedAtUtc);
