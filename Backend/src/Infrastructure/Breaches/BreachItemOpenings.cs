using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Records which folders, files and messages a hacker opened. As with <see cref="BreachNodeOpenings"/>, a record cannot be saved at
/// the same moment as the end of its breach. The caller saves the session.
/// </summary>
internal sealed class BreachItemOpenings(TimeProvider timeProvider)
{
    /// <summary>Appends what a won challenge opened.</summary>
    /// <param name="nodeVersion">The version of the node whose lock was beaten.</param>
    /// <returns><see langword="false"/> when the breach has ended.</returns>
    public Task<bool> TryAppendHackedAsync(IDocumentSession session, OpenBreach breach, BreachedItem item, long nodeVersion,
        Guid challengeId, CancellationToken cancellationToken) =>
        TryAppendAsync(session, breach, open => Opened(open, item, nodeVersion, challengeId), cancellationToken);

    /// <summary>
    /// Appends a reading of an open file or message. The first in the breach opens the item; a later one, or the reading of a
    /// hacked item, only tells when it was read last.
    /// </summary>
    /// <returns><see langword="false"/> when the breach has ended.</returns>
    public Task<bool> TryAppendReadAsync(IDocumentSession session, OpenBreach breach, BreachedItem item, long nodeVersion,
        CancellationToken cancellationToken) =>
        TryAppendAsync(session, breach,
            open => open.OpenedItems.Any(opened => opened.ItemId == item.ItemId)
                ? new BreachItemOpenedAgain(open.BreachId, item, timeProvider.GetUtcNow())
                : Opened(open, item, nodeVersion, challengeId: null),
            cancellationToken);

    /// <summary>Appends that the file or message was shown decoding, once.</summary>
    /// <returns><see langword="false"/> when the breach has ended.</returns>
    public Task<bool> TryAppendDecodedAsync(IDocumentSession session, OpenBreach breach, Guid itemId,
        CancellationToken cancellationToken) =>
        TryAppendAsync(session, breach,
            open => open.DecodedItemIds.Contains(itemId)
                ? null
                : new BreachFileDecoded(open.BreachId, itemId, timeProvider.GetUtcNow()),
            cancellationToken);

    private BreachItemOpened Opened(BreachDocument open, BreachedItem item, long nodeVersion, Guid? challengeId) =>
        new(open.BreachId, open.CharacterId, open.NetworkId, open.DeviceId, item, nodeVersion, challengeId,
            timeProvider.GetUtcNow());

    /// <param name="eventOf">The event to append; <see langword="null"/> for none.</param>
    private static async Task<bool> TryAppendAsync(IDocumentSession session, OpenBreach breach,
        Func<BreachDocument, object?> eventOf, CancellationToken cancellationToken)
    {
        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (!stream.Aggregate.IsStillOpen(breach))
        {
            return false;
        }

        if (eventOf(stream.Aggregate) is { } recorded)
        {
            stream.AppendOne(recorded);
        }

        return true;
    }
}
