using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// Reads the owner's Storage on the network. The owner sees every folder and file, whatever its level. Every request
/// answers <see cref="StorageOutcome.Closed"/> when the character does not have the network.
/// </summary>
public interface IStorageService
{
    /// <summary>The Storage's tree; opening it the first time gives the Storage its identifier.</summary>
    Task<StorageResult<StorageDetails>> GetStorageAsync(StorageOwner owner, CancellationToken cancellationToken = default);

    Task<StorageResult<StorageFileDetails>> GetFileAsync(StorageOwner owner, Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary>Shows a body being written. Saves nothing.</summary>
    /// <param name="fileId">The file being edited, whose pictures and videos may stay; <see langword="null"/> for a new file.</param>
    Task<StorageResult<IReadOnlyList<ContentBlock>>> PreviewBodyAsync(StorageOwner owner, Guid? fileId, string? body,
        CancellationToken cancellationToken = default);
}
