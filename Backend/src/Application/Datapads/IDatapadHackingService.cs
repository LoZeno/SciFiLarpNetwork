namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// Datapads as hackers see them on the Computer screen (SPEC-37): the openings and the tree of
/// <see cref="IDatapadReaderService"/>, never the text of a file. The caller checks that the character can hack.
/// </summary>
public interface IDatapadHackingService
{
    /// <summary>Opens the datapad by the rules of <see cref="IDatapadReaderService.OpenAsync"/>.</summary>
    /// <returns>The datapad; its locks say their level while the game settings show levels to hackers.</returns>
    Task<DatapadReaderResult<OpenedDatapad>> OpenAsync(DatapadReader reader, string? code,
        CancellationToken cancellationToken = default);

    /// <returns>The same as <see cref="OpenAsync"/>, for an opening made before on either screen.</returns>
    Task<DatapadReaderResult<OpenedDatapad>> GetOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken = default);
}
