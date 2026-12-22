namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="ParentFolderId">The folder holding it; <see langword="null"/> at the top of the Storage.</param>
/// <param name="Version">Changes with every change to this folder only.</param>
public sealed record StorageFolderSummary(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    DateTimeOffset CreatedAtUtc,
    long Version);
