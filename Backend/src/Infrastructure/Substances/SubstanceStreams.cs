using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;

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
            try
            {
                var stream = await session.Events.FetchForWriting<TDocument>(id, expectedVersion, cancellationToken);
                return stream.Aggregate is null ? (SubstanceOutcome.NotFound, null) : (SubstanceOutcome.Succeeded, stream);
            }
            catch (ConcurrencyException)
            {
                return await session.LoadAsync<TDocument>(id, cancellationToken) is null
                    ? (SubstanceOutcome.NotFound, null)
                    : (SubstanceOutcome.StaleVersion, null);
            }
        }
    }
}
