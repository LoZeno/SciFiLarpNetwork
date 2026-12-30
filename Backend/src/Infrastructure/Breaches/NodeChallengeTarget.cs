using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The inboxes, or the Storages, of a breached network. Only the nodes listed in an open breach can be reached, and a
/// success opens the node for the rest of that breach.
/// </summary>
internal sealed class NodeChallengeTarget(BreachNodeKind kind, BreachNodeReader nodes, BreachNodeOpenings openings)
    : IChallengeTarget
{
    public HackingTarget Kind => kind.Target;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken) =>
        BreachOf(actor) is { } breach
        && await session.FindOpenBreachAsync(breach, cancellationToken) is { } open
        && await FindNodeAsync(session, breach, targetId, cancellationToken) is { } node
            ? new ChallengeTargetState(node.TargetName, node.IsOpenIn(open) ? 0 : node.Level,
                Version: node.LevelRaisedVersion)
            : null;

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        Guid? challengeId, CancellationToken cancellationToken)
    {
        // A level raised since the state was read has not been beaten, so the node stays closed.
        if (BreachOf(actor) is { } breach
            && await FindNodeAsync(session, breach, targetId, cancellationToken) is { } node
            && node.LevelRaisedVersion == state.Version)
        {
            await openings.TryAppendAsync(session, breach, node, challengeId, cancellationToken);
        }
    }

    private static OpenBreach? BreachOf(ChallengeActor actor) =>
        actor is { BreachId: { } breachId, NetworkId: { } networkId }
            ? new OpenBreach(breachId, actor.CharacterId, networkId)
            : null;

    private async Task<ReachableNode?> FindNodeAsync(IQuerySession session, OpenBreach breach, Guid nodeId,
        CancellationToken cancellationToken) =>
        await nodes.FindAsync(session, breach, nodeId, cancellationToken) is { } node && node.Kind == kind ? node : null;
}
