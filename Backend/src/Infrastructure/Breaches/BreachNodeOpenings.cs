using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Opens nodes. An opening is in the stream of the hacker's breaches, so it cannot be saved at the same moment as the end
/// of its breach.
/// </summary>
internal sealed class BreachNodeOpenings(TimeProvider timeProvider)
{
    /// <summary>
    /// Appends the opening to <paramref name="session"/>, which the caller saves. Nothing is appended when the node is
    /// already open.
    /// </summary>
    /// <param name="challengeId">The won challenge, or <see langword="null"/> when none was needed.</param>
    /// <returns><see langword="false"/> when the breach has ended.</returns>
    public async Task<bool> TryAppendAsync(IDocumentSession session, OpenBreach breach, ReachableNode node,
        Guid? challengeId, CancellationToken cancellationToken)
    {
        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (!stream.Aggregate.IsStillOpen(breach))
        {
            return false;
        }

        if (!node.IsOpenIn(stream.Aggregate))
        {
            stream.AppendOne(new BreachNodeOpened(breach.BreachId, breach.CharacterId, breach.NetworkId,
                stream.Aggregate.DeviceId, node.Kind, node.NodeId, node.Label, node.TargetName, node.Level,
                node.LevelRaisedVersion, challengeId, timeProvider.GetUtcNow(), node.Version));
        }

        return true;
    }
}
