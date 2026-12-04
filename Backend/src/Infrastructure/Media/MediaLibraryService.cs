using Marten;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media;

/// <summary>
/// The file and its upload event cannot commit together, so the file is written first and deleted again when the event
/// does not commit; a removal commits its event first and then deletes the file.
/// </summary>
internal sealed class MediaLibraryService(
    AttributedSessionFactory sessions,
    MediaFileStore files,
    IEnumerable<IMediaUseCheck> useChecks,
    TimeProvider timeProvider)
    : IMediaLibraryService
{
    public async Task<IReadOnlyList<MediaSummary>> GetMediaAsync(MediaOrigin? origin = null,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var query = session.Query<MediaDocument>().Where(item => !item.IsRemoved);
        if (origin is { } wanted)
        {
            query = query.Where(item => item.Origin == wanted);
        }

        var media = await query
            .OrderByDescending(item => item.UploadedAtUtc)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        var administrators = await AdministratorNames.LoadAsync(session, media.Select(item => item.UploadedBy), cancellationToken);
        return [.. media.Select(item => item.ToSummary(administrators))];
    }

    public async Task<MediaResult<MediaSummary>> UploadMediaAsync(string? name, MediaOrigin origin, Stream content,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(origin))
        {
            return Failure(MediaOutcome.InvalidOrigin);
        }

        if (!MediaTexts.IsValidName(name))
        {
            return Failure(MediaOutcome.InvalidName);
        }

        var mediaId = Guid.NewGuid();
        var folder = FolderOf(origin);
        MediaOutcome outcome;
        try
        {
            outcome = await StoreAsync(mediaId, origin, name!.Trim(), content, cancellationToken);
        }
        catch
        {
            files.DeleteTemporary(folder, mediaId);
            files.Delete(folder, mediaId);
            throw;
        }

        if (outcome != MediaOutcome.Succeeded)
        {
            files.DeleteTemporary(folder, mediaId);
            return Failure(outcome);
        }

        return new MediaResult<MediaSummary>(MediaOutcome.Succeeded, await CommittedSummaryAsync(mediaId));
    }

    /// <summary>
    /// Reads back media whose upload has committed. It ignores the request's cancellation: the upload is done, and a
    /// cancelled read must not look like a failed upload, whose file would then be deleted.
    /// </summary>
    private async Task<MediaSummary> CommittedSummaryAsync(Guid mediaId)
    {
        await using var session = sessions.QuerySession();
        var saved = await session.LoadAsync<MediaDocument>(mediaId, CancellationToken.None);
        var administrators = await AdministratorNames.LoadAsync(session, [saved!.UploadedBy], CancellationToken.None);
        return saved.ToSummary(administrators);
    }

    public async Task<MediaOutcome> RemoveMediaAsync(Guid mediaId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<MediaDocument>(mediaId, cancellationToken);
        if (stream.Aggregate is not { IsRemoved: false } media)
        {
            return MediaOutcome.NotFound;
        }

        if (await IsUsedAsync(session, mediaId, cancellationToken))
        {
            return MediaOutcome.InUse;
        }

        stream.AppendOne(new MediaRemoved(mediaId, timeProvider.GetUtcNow()));
        if (!await session.TrySaveChangesAsync(cancellationToken))
        {
            return MediaOutcome.ConcurrentChange;
        }

        files.Delete(FolderOf(media.Origin), mediaId);
        return MediaOutcome.Succeeded;
    }

    public async Task<MediaContent?> OpenMediaAsync(Guid mediaId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.LoadAsync<MediaDocument>(mediaId, cancellationToken) is { IsRemoved: false } media &&
               files.Open(FolderOf(media.Origin), mediaId) is { } content
            ? new MediaContent(media.MediaType, content)
            : null;
    }

    private async Task<bool> IsUsedAsync(IQuerySession session, Guid mediaId, CancellationToken cancellationToken)
    {
        foreach (var check in useChecks)
        {
            if (await check.IsUsedAsync(session, mediaId, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Checks the upload, gives the file its final name, and commits the upload event.</summary>
    private async Task<MediaOutcome> StoreAsync(Guid mediaId, MediaOrigin origin, string name, Stream content,
        CancellationToken cancellationToken)
    {
        var folder = FolderOf(origin);
        if (await files.WriteTemporaryAsync(folder, mediaId, content, MediaFormats.MaximumByteCount, cancellationToken)
            is not { } byteCount)
        {
            return MediaOutcome.TooLarge;
        }

        var start = await files.ReadTemporaryStartAsync(folder, mediaId, MediaFormats.MaximumPictureByteCount, cancellationToken);
        if (MediaFormats.Inspect(start) is not { } media)
        {
            return MediaOutcome.InvalidFile;
        }

        if (!MediaFormats.HasAcceptedSize(media, byteCount))
        {
            return MediaOutcome.TooLarge;
        }

        if (!MediaFormats.HasAcceptedDimensions(media))
        {
            return MediaOutcome.DimensionsTooLarge;
        }

        files.CommitTemporary(folder, mediaId);
        await using var session = sessions.OpenSession();
        session.Events.StartStream<MediaDocument>(mediaId, new MediaUploaded(
            mediaId, origin, name, media.MediaType, media.Kind, byteCount, media.Width, media.Height,
            timeProvider.GetUtcNow()));
        await session.SaveChangesAsync(cancellationToken);
        return MediaOutcome.Succeeded;
    }

    /// <summary>Each origin has its own subfolder, fixed here; the origin never becomes a path by itself.</summary>
    private static MediaFolder FolderOf(MediaOrigin origin) => origin switch
    {
        MediaOrigin.News => MediaFolder.News,
        MediaOrigin.Datapads => MediaFolder.Datapads,
        MediaOrigin.Messages => MediaFolder.Messages,
        _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, null)
    };

    private static MediaResult<MediaSummary> Failure(MediaOutcome outcome) => new(outcome, null);
}
