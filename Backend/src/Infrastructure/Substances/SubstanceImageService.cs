using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>
/// Substance pictures follow the network image rules (<see cref="NetworkImageFormats"/>). The file and its event cannot
/// commit together, so the file is written first and deleted again when the event does not commit. Every upload gets a
/// new identifier, and files are never deleted afterwards, so history and clones keep their references.
/// </summary>
internal sealed class SubstanceImageService(AttributedSessionFactory sessions, MediaFileStore files, TimeProvider timeProvider)
    : ISubstanceImageService
{
    public async Task<SubstanceResult<SubstanceSummary>> SetImageAsync(Guid substanceId, long expectedVersion, byte[] content,
        CancellationToken cancellationToken = default)
    {
        if (content.Length > NetworkImageFormats.MaximumByteCount)
        {
            return Failure(SubstanceOutcome.ImageTooLarge);
        }

        if (NetworkImageFormats.Inspect(content) is not { } image)
        {
            return Failure(SubstanceOutcome.InvalidImage);
        }

        if (!NetworkImageFormats.HasAcceptedDimensions(image))
        {
            return Failure(SubstanceOutcome.ImageDimensionsTooLarge);
        }

        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceDocument>(substanceId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        var imageId = Guid.NewGuid();
        session.Store(new SubstanceImageFileDocument(imageId, substanceId, image.MediaType, content.Length));
        stream.AppendOne(new SubstanceImageSet(substanceId, imageId, image.MediaType, content.Length, timeProvider.GetUtcNow()));
        return await CommitWithFileAsync(session, current, imageId, content, expectedVersion, cancellationToken);
    }

    public async Task<SubstanceResult<SubstanceSummary>> RemoveImageAsync(Guid substanceId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceDocument>(substanceId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        if (current.ImageId is null)
        {
            return SubstanceResult<SubstanceSummary>.Success(await session.SummarizeAsync(current, cancellationToken));
        }

        stream.AppendOne(new SubstanceImageRemoved(substanceId, timeProvider.GetUtcNow()));
        return await session.SaveSubstanceAsync(sessions, substanceId, expectedVersion, current.NormalizedName, cancellationToken);
    }

    public async Task<SubstanceImage?> GetImageAsync(Guid imageId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<SubstanceImageFileDocument>(imageId, cancellationToken) is not { } image ||
            files.Open(MediaFolder.SubstanceImages, imageId) is not { } file)
        {
            return null;
        }

        await using (file)
        {
            using var content = new MemoryStream(image.ByteCount);
            await file.CopyToAsync(content, cancellationToken);
            return new SubstanceImage(image.Id, image.MediaType, content.ToArray());
        }
    }

    /// <summary>
    /// Stores the file, then commits the session; the file is deleted again unless the session commits. Reading the
    /// substance back comes after that decision, so a failed read-back never deletes the file of a committed event.
    /// </summary>
    private async Task<SubstanceResult<SubstanceSummary>> CommitWithFileAsync(IDocumentSession session, SubstanceDocument current,
        Guid imageId, byte[] content, long expectedVersion, CancellationToken cancellationToken)
    {
        SubstanceOutcome outcome;
        try
        {
            outcome = await StoreFileAsync(imageId, content, cancellationToken)
                ? await session.CommitSubstanceAsync(sessions, current.Id, expectedVersion, current.NormalizedName, cancellationToken)
                : SubstanceOutcome.ImageTooLarge;
        }
        catch
        {
            DeleteImageFiles(imageId);
            throw;
        }

        if (outcome != SubstanceOutcome.Succeeded)
        {
            DeleteImageFiles(imageId);
            return Failure(outcome);
        }

        return SubstanceResult<SubstanceSummary>.Success(await session.ReadBackSubstanceAsync(current.Id));
    }

    /// <summary>
    /// Writes and commits the file. The upload was already checked against the same limit, so a refusal here only
    /// happens if the two checks drift apart; it then commits nothing rather than a cut-off file.
    /// </summary>
    private async Task<bool> StoreFileAsync(Guid imageId, byte[] content, CancellationToken cancellationToken)
    {
        using var upload = new MemoryStream(content, writable: false);
        if (await files.WriteTemporaryAsync(MediaFolder.SubstanceImages, imageId, upload,
                NetworkImageFormats.MaximumByteCount, cancellationToken) is null)
        {
            return false;
        }

        files.CommitTemporary(MediaFolder.SubstanceImages, imageId);
        return true;
    }

    private void DeleteImageFiles(Guid imageId)
    {
        files.DeleteTemporary(MediaFolder.SubstanceImages, imageId);
        files.Delete(MediaFolder.SubstanceImages, imageId);
    }

    private static SubstanceResult<SubstanceSummary> Failure(SubstanceOutcome outcome) =>
        SubstanceResult<SubstanceSummary>.Failure(outcome);
}
