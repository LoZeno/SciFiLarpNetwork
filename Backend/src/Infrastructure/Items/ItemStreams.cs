using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

/// <summary>Command steps shared by the item services.</summary>
internal static class ItemStreams
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// Fetches a stream for writing at <paramref name="expectedVersion"/>. A missing stream is
        /// <see cref="ItemOutcome.NotFound"/>; a stream at another version is <see cref="ItemOutcome.StaleVersion"/>.
        /// </summary>
        public async Task<(ItemOutcome Outcome, IEventStream<TDocument>? Stream)> FetchExpectedAsync<TDocument>(
            Guid id,
            long expectedVersion,
            CancellationToken cancellationToken)
            where TDocument : class
        {
            var (fetch, stream) = await session.FetchForEditAsync<TDocument>(id, expectedVersion, cancellationToken);
            return (fetch switch
            {
                EditFetch.Found => ItemOutcome.Succeeded,
                EditFetch.NotFound => ItemOutcome.NotFound,
                _ => ItemOutcome.StaleVersion
            }, stream);
        }
    }

    public static ItemOutcome ToItemOutcome(this CommitLoss loss) =>
        loss == CommitLoss.StaleVersion ? ItemOutcome.StaleVersion : ItemOutcome.ConcurrentChange;

    public static ItemOutcome ToItemOutcome(this ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.TooLarge => ItemOutcome.ImageTooLarge,
            ImageRefusal.Invalid => ItemOutcome.InvalidImage,
            _ => ItemOutcome.ImageDimensionsTooLarge
        };
}
