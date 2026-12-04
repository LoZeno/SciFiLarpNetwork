using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

/// <summary>Edit steps shared by the item, substance, and condition catalogs.</summary>
internal static class CatalogWrites
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// Fetches a stream for writing at <paramref name="expectedVersion"/>. A missing stream is
        /// <see cref="EditFetch.NotFound"/>; a stream at another version is <see cref="EditFetch.StaleVersion"/>.
        /// </summary>
        public async Task<(EditFetch Fetch, IEventStream<TDocument>? Stream)> FetchForEditAsync<TDocument>(
            Guid id,
            long expectedVersion,
            CancellationToken cancellationToken)
            where TDocument : class
        {
            try
            {
                var stream = await session.Events.FetchForWriting<TDocument>(id, expectedVersion, cancellationToken);
                return stream.Aggregate is null ? (EditFetch.NotFound, null) : (EditFetch.Found, stream);
            }
            catch (ConcurrencyException)
            {
                return await session.LoadAsync<TDocument>(id, cancellationToken) is null
                    ? (EditFetch.NotFound, null)
                    : (EditFetch.StaleVersion, null);
            }
        }
    }

    /// <summary>
    /// After a stream version check rejected a commit: <see cref="CommitLoss.StaleVersion"/> only when the edited record
    /// itself moved on from <paramref name="editedVersion"/>; a creation, which has no edited version, or an edit of a
    /// record that had not moved on lost to a change of shared data, which is <see cref="CommitLoss.ConcurrentChange"/>.
    /// </summary>
    public static async Task<CommitLoss> LostRaceAsync<TDocument>(
        AttributedSessionFactory sessions,
        Guid id,
        long? editedVersion,
        Func<TDocument, long> versionOf,
        CancellationToken cancellationToken)
        where TDocument : class
    {
        if (editedVersion is not { } version)
        {
            return CommitLoss.ConcurrentChange;
        }

        await using var query = sessions.QuerySession();
        return await query.LoadAsync<TDocument>(id, cancellationToken) is { } current && versionOf(current) == version
            ? CommitLoss.ConcurrentChange
            : CommitLoss.StaleVersion;
    }
}
