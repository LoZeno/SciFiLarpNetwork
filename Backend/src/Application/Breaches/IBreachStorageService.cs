namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// The folders and files of the Storages a hacker has opened (WEBFORM-11). Locked ones open by a hacking challenge only, by
/// the gate rule of SPEC-37 with the Storage's own level at the top.
/// </summary>
public interface IBreachStorageService
{
    Task<BreachContentResult<BreachStorage>> GetAsync(OpenBreach breach, Guid nodeId,
        CancellationToken cancellationToken = default);

    /// <summary>Reads an open file. The first time in the breach is recorded; again changes nothing.</summary>
    Task<BreachContentResult<BreachFileDetails>> OpenFileAsync(OpenBreach breach, Guid nodeId, Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary>Records that the text of a hacked file was shown decoding, so it does not decode again in the breach.</summary>
    /// <returns><see langword="null"/> when it is recorded, or was before.</returns>
    Task<BreachNodeRefusal?> MarkDecodedAsync(OpenBreach breach, Guid nodeId, Guid fileId,
        CancellationToken cancellationToken = default);
}
