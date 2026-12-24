using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// Datapads as players read them (WEBFORM-17). A player opens a datapad first; everything after that names the opening,
/// which works only for the session that made it and only while its access code is the datapad's current one.
/// </summary>
public interface IDatapadReaderService
{
    /// <summary>Opens the datapad with the access code and records the opening. An archived datapad opens too.</summary>
    Task<DatapadReaderResult<OpenedDatapad>> OpenAsync(DatapadReader reader, string? accessCode,
        CancellationToken cancellationToken = default);

    Task<DatapadReaderResult<OpenedDatapad>> GetOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken = default);

    Task<DatapadReaderResult<OpenedDatapadFileDetails>> GetFileAsync(DatapadReader reader, Guid openingId, Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary><b>Save to Storage</b>: copies an open file by the rules of <see cref="IStorageCopyService"/>.</summary>
    Task<StorageResult<SavedStorageItem>> SaveToStorageAsync(DatapadReader reader, Guid openingId, Guid fileId,
        Guid requestId, CancellationToken cancellationToken = default);
}
