using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>Substance pictures, stored and checked by <see cref="CatalogImageFiles"/>.</summary>
internal sealed class SubstanceImageService(AttributedSessionFactory sessions, MediaFileStore files, TimeProvider timeProvider)
    : ISubstanceImageService
{
    private readonly CatalogImageFiles images = new(files, MediaFolder.SubstanceImages);

    public async Task<SubstanceResult<SubstanceSummary>> SetImageAsync(Guid substanceId, long expectedVersion, byte[] content,
        CancellationToken cancellationToken = default)
    {
        var (image, refusal) = CatalogImageFiles.Check(content);
        if (image is null)
        {
            return Failure(refusal!.Value.ToSubstanceOutcome());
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
        var commitOutcome = SubstanceOutcome.Succeeded;
        var (committed, storeRefusal) = await images.CommitWithFileAsync(imageId, content, async () =>
        {
            commitOutcome = await session.CommitSubstanceAsync(sessions, current.Id, expectedVersion, current.NormalizedName,
                cancellationToken);
            return commitOutcome == SubstanceOutcome.Succeeded;
        }, cancellationToken);
        return committed
            ? SubstanceResult<SubstanceSummary>.Success(await session.ReadBackSubstanceAsync(current.Id))
            : Failure(storeRefusal?.ToSubstanceOutcome() ?? commitOutcome);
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
        return await query.LoadAsync<SubstanceImageFileDocument>(imageId, cancellationToken) is { } image &&
               await images.ReadAsync(imageId, image.ByteCount, cancellationToken) is { } content
            ? new SubstanceImage(image.Id, image.MediaType, content)
            : null;
    }

    private static SubstanceResult<SubstanceSummary> Failure(SubstanceOutcome outcome) =>
        SubstanceResult<SubstanceSummary>.Failure(outcome);
}
