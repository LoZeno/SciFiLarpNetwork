using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Media;

namespace SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

/// <summary>
/// Catalog pictures in one media folder. They follow the network image rules (<see cref="NetworkImageFormats"/>). A file
/// and its event cannot commit together, so the file is written first and deleted again when the event does not commit.
/// Every upload gets a new identifier, and files are never deleted afterwards, so history and clones keep their
/// references.
/// </summary>
internal sealed class CatalogImageFiles(MediaFileStore files, MediaFolder folder)
{
    /// <summary>The checked picture; <see langword="null"/> with the reason when it is refused.</summary>
    public static (NetworkImageInfo? Image, ImageRefusal? Refusal) Check(byte[] content)
    {
        if (content.Length > NetworkImageFormats.MaximumByteCount)
        {
            return (null, ImageRefusal.TooLarge);
        }

        if (NetworkImageFormats.Inspect(content) is not { } image)
        {
            return (null, ImageRefusal.Invalid);
        }

        return NetworkImageFormats.HasAcceptedDimensions(image) ? (image, null) : (null, ImageRefusal.DimensionsTooLarge);
    }

    /// <summary>
    /// Stores the file, then runs <paramref name="commit"/>; the file is deleted again unless it returns
    /// <see langword="true"/>. A file the store refuses commits nothing and gives <see cref="ImageRefusal.TooLarge"/>:
    /// the upload was already checked against the same limit, so this only happens if the two checks drift apart.
    /// </summary>
    /// <returns>Whether the commit succeeded, or the store's refusal.</returns>
    public async Task<(bool Committed, ImageRefusal? Refusal)> CommitWithFileAsync(Guid imageId, byte[] content,
        Func<Task<bool>> commit, CancellationToken cancellationToken)
    {
        try
        {
            if (!await StoreFileAsync(imageId, content, cancellationToken))
            {
                DeleteFiles(imageId);
                return (false, ImageRefusal.TooLarge);
            }

            if (await commit())
            {
                return (true, null);
            }
        }
        catch
        {
            DeleteFiles(imageId);
            throw;
        }

        DeleteFiles(imageId);
        return (false, null);
    }

    /// <summary>The stored picture; <see langword="null"/> when its file is missing.</summary>
    public async Task<byte[]?> ReadAsync(Guid imageId, int byteCount, CancellationToken cancellationToken)
    {
        if (files.Open(folder, imageId) is not { } file)
        {
            return null;
        }

        await using (file)
        {
            using var content = new MemoryStream(byteCount);
            await file.CopyToAsync(content, cancellationToken);
            return content.ToArray();
        }
    }

    private async Task<bool> StoreFileAsync(Guid imageId, byte[] content, CancellationToken cancellationToken)
    {
        using var upload = new MemoryStream(content, writable: false);
        if (await files.WriteTemporaryAsync(folder, imageId, upload, NetworkImageFormats.MaximumByteCount, cancellationToken) is null)
        {
            return false;
        }

        files.CommitTemporary(folder, imageId);
        return true;
    }

    private void DeleteFiles(Guid imageId)
    {
        files.DeleteTemporary(folder, imageId);
        files.Delete(folder, imageId);
    }
}
