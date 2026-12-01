using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>Command steps shared by the substance services.</summary>
internal static class SubstanceStreams
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// Fetches a stream for writing at <paramref name="expectedVersion"/>. A missing stream is
        /// <see cref="SubstanceOutcome.NotFound"/>; a stream at another version is <see cref="SubstanceOutcome.StaleVersion"/>.
        /// </summary>
        public async Task<(SubstanceOutcome Outcome, IEventStream<TDocument>? Stream)> FetchExpectedSubstanceAsync<TDocument>(
            Guid id,
            long expectedVersion,
            CancellationToken cancellationToken)
            where TDocument : class
        {
            var (fetch, stream) = await session.FetchForEditAsync<TDocument>(id, expectedVersion, cancellationToken);
            return (fetch.ToSubstanceOutcome(), stream);
        }
    }

    public static SubstanceOutcome ToSubstanceOutcome(this EditFetch fetch) =>
        fetch switch
        {
            EditFetch.Found => SubstanceOutcome.Succeeded,
            EditFetch.NotFound => SubstanceOutcome.NotFound,
            EditFetch.StaleVersion => SubstanceOutcome.StaleVersion,
            _ => throw new ArgumentOutOfRangeException(nameof(fetch), fetch, null)
        };

    public static SubstanceOutcome ToSubstanceOutcome(this CommitLoss loss) =>
        loss switch
        {
            CommitLoss.ConcurrentChange => SubstanceOutcome.ConcurrentChange,
            CommitLoss.StaleVersion => SubstanceOutcome.StaleVersion,
            _ => throw new ArgumentOutOfRangeException(nameof(loss), loss, null)
        };

    public static SubstanceOutcome ToSubstanceOutcome(this ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.TooLarge => SubstanceOutcome.ImageTooLarge,
            ImageRefusal.Invalid => SubstanceOutcome.InvalidImage,
            ImageRefusal.DimensionsTooLarge => SubstanceOutcome.ImageDimensionsTooLarge,
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null)
        };
}
