namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <param name="MediaIds">The library media the body places, each once, in the order they first appear.</param>
/// <param name="Version">The stream version of the file's last addition, edit, removal or restoration.</param>
public sealed record StoredDatapadFile(
    Guid Id,
    Guid? ParentFolderId,
    string Title,
    string NormalizedTitle,
    string Body,
    int EncryptionLevel,
    Guid[] MediaIds,
    DateTimeOffset CreatedAtUtc,
    long Version,
    bool IsRemoved)
{
    /// <summary>Who removed it and when; <see langword="null"/> while it is in the datapad.</summary>
    public StoredDatapadRemoval? Removal { get; init; }
}
