namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// The folders and files of a datapad. Each command answers with the datapad's updated tree. Adding the same identifier
/// again with the same values returns the tree and changes nothing; with other values, or when the identifier is used by
/// a removed folder or file, it reports <see cref="DatapadOutcome.IdInUse"/>. An edit or removal based on a version other
/// than the folder's or file's current one reports <see cref="DatapadOutcome.ConcurrentChange"/>.
/// </summary>
public interface IDatapadTreeService
{
    /// <summary>A current file with its body; <see langword="null"/> when the datapad or the file does not exist.</summary>
    Task<DatapadFileDetails?> GetFileAsync(Guid datapadId, Guid fileId, CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadDetails>> AddFolderAsync(Guid datapadId, Guid folderId, DatapadFolderDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>Replaces the folder's values; a new parent folder moves it.</summary>
    Task<DatapadResult<DatapadDetails>> EditFolderAsync(Guid datapadId, Guid folderId, long expectedVersion,
        DatapadFolderDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>Removes an empty folder.</summary>
    Task<DatapadResult<DatapadDetails>> RemoveFolderAsync(Guid datapadId, Guid folderId, long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadDetails>> AddFileAsync(Guid datapadId, Guid fileId, DatapadFileDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>Replaces the file's values; a new parent folder moves it.</summary>
    Task<DatapadResult<DatapadDetails>> EditFileAsync(Guid datapadId, Guid fileId, long expectedVersion,
        DatapadFileDefinition definition, CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadDetails>> RemoveFileAsync(Guid datapadId, Guid fileId, long expectedVersion,
        CancellationToken cancellationToken = default);
}
