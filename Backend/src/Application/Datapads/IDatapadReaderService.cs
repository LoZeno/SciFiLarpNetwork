using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// Datapads as players read them (WEBFORM-17, WEBFORM-18). A player opens a datapad first; everything after that names
/// the opening, which works only for the session that made it and only while the code it was made with still works: the
/// card scanned is active, or the access code typed is the datapad's current one.
/// </summary>
public interface IDatapadReaderService
{
    /// <summary>Opens the datapad and records the opening. An archived datapad opens too.</summary>
    /// <param name="code">The datapad's access code, or the QR code of one of its cards; their lengths tell them apart.</param>
    Task<DatapadReaderResult<OpenedDatapad>> OpenAsync(DatapadReader reader, string? code,
        CancellationToken cancellationToken = default);

    Task<DatapadReaderResult<OpenedDatapad>> GetOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken = default);

    Task<DatapadReaderResult<OpenedDatapadFileDetails>> GetFileAsync(DatapadReader reader, Guid openingId, Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary><b>Save to Storage</b>: copies an open file by the rules of <see cref="IStorageCopyService"/>.</summary>
    /// <param name="acceptsLessProtectedCopy">Whether the player agreed to a copy less protected than the file.</param>
    Task<StorageResult<SavedStorageItem>> SaveToStorageAsync(DatapadReader reader, Guid openingId, Guid fileId,
        Guid requestId, bool acceptsLessProtectedCopy, CancellationToken cancellationToken = default);

    /// <summary>Records that the player saw the text of a hacked file decode, so that it never does again.</summary>
    Task<DatapadReaderOutcome> MarkDecodedAsync(DatapadReader reader, Guid openingId, Guid fileId,
        CancellationToken cancellationToken = default);
}
