namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <param name="Version">The stream version of the folder's last addition, edit, removal or restoration.</param>
public sealed record StoredDatapadFolder(
    Guid Id,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset CreatedAtUtc,
    long Version,
    bool IsRemoved)
{
    /// <summary>Who removed it and when; <see langword="null"/> while it is in the datapad.</summary>
    public StoredDatapadRemoval? Removal { get; init; }
}
