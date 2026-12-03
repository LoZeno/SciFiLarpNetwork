namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <param name="Version">The stream version of the folder's last addition, edit or removal.</param>
public sealed record StoredDatapadFolder(
    Guid Id,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset CreatedAtUtc,
    long Version,
    bool IsRemoved);
