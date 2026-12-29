namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Players deleting folders and files from a read-write datapad they opened (SPEC-66).</summary>
public interface IDatapadDeletionService
{
    /// <summary>
    /// Deletes an open file, or an open and empty folder. The same request sent again succeeds and changes nothing more.
    /// </summary>
    Task<DatapadReaderOutcome> DeleteAsync(DatapadReader reader, DatapadDeletion deletion,
        CancellationToken cancellationToken = default);

    /// <summary>Settles a delete whose answer never arrived: if it was not carried out, it never will be.</summary>
    Task<DatapadReaderResult<ClosedDatapadDeletion>> CloseRequestAsync(DatapadReader reader, Guid requestId,
        CancellationToken cancellationToken = default);
}
