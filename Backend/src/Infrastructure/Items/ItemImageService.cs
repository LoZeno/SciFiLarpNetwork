using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Events.ItemEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

/// <summary>Item pictures, stored and checked by <see cref="CatalogImageFiles"/>.</summary>
internal sealed class ItemImageService(AttributedSessionFactory sessions, MediaFileStore files, TimeProvider timeProvider)
    : IItemImageService
{
    private readonly CatalogImageFiles images = new(files, MediaFolder.ItemImages);

    public async Task<ItemResult<ItemSummary>> SetImageAsync(Guid itemId, long expectedVersion, byte[] content,
        CancellationToken cancellationToken = default)
    {
        var (image, refusal) = CatalogImageFiles.Check(content);
        if (image is null)
        {
            return ItemResult<ItemSummary>.Failure(refusal!.Value.ToItemOutcome());
        }

        await using var session = sessions.OpenSession();
        var (outcome, stream) = await session.FetchExpectedAsync<ItemDocument>(itemId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return ItemResult<ItemSummary>.Failure(outcome);
        }

        var imageId = Guid.NewGuid();
        session.Store(new ItemImageFileDocument(imageId, itemId, image.MediaType, content.Length));
        stream.AppendOne(new ItemImageSet(itemId, imageId, image.MediaType, content.Length, timeProvider.GetUtcNow()));
        var commitOutcome = ItemOutcome.Succeeded;
        var (committed, storeRefusal) = await images.CommitWithFileAsync(imageId, content, async () =>
        {
            commitOutcome = await session.CommitItemAsync(sessions, current.Id, expectedVersion,
                ItemWrites.NameOrRecipeConflict(sessions, current.Id, current.NormalizedName), cancellationToken);
            return commitOutcome == ItemOutcome.Succeeded;
        }, cancellationToken);
        return committed
            ? ItemResult<ItemSummary>.Success(await session.ReadBackItemAsync(current.Id))
            : ItemResult<ItemSummary>.Failure(storeRefusal?.ToItemOutcome() ?? commitOutcome);
    }

    public async Task<ItemResult<ItemSummary>> RemoveImageAsync(Guid itemId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (outcome, stream) = await session.FetchExpectedAsync<ItemDocument>(itemId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return ItemResult<ItemSummary>.Failure(outcome);
        }

        if (current.ImageId is null)
        {
            return ItemResult<ItemSummary>.Success(await session.SummarizeAsync(current, cancellationToken));
        }

        stream.AppendOne(new ItemImageRemoved(itemId, timeProvider.GetUtcNow()));
        return await session.SaveItemAsync(sessions, itemId, expectedVersion,
            ItemWrites.NameOrRecipeConflict(sessions, itemId, current.NormalizedName), cancellationToken);
    }

    public async Task<ItemImage?> GetImageAsync(Guid imageId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<ItemImageFileDocument>(imageId, cancellationToken) is { } image &&
               await images.ReadAsync(imageId, image.ByteCount, cancellationToken) is { } content
            ? new ItemImage(image.Id, image.MediaType, content)
            : null;
    }
}
