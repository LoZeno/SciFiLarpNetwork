using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class BreachNodeService(
    AttributedSessionFactory sessions,
    BreachNodeReader reader,
    BreachNodeOpenings openings,
    TimeProvider timeProvider) : IBreachNodeService
{
    public async Task<BreachNodePage> GetPageAsync(OpenBreach breach, string? search = null, int pageNumber = 1,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var part = search?.Trim() ?? "";
        ReachableNode[] found =
        [
            .. (await reader.ListAsync(session, breach, cancellationToken))
                .Where(node => node.Label.Contains(part, StringComparison.OrdinalIgnoreCase))
        ];
        var pageCount = Math.Max(1, (int)Math.Ceiling(found.Length / (double)BreachRules.NodePageSize));
        var page = Math.Clamp(pageNumber, 1, pageCount);
        var open = await session.FindOpenBreachAsync(breach, cancellationToken);
        var challenge = await session.LoadAsync<HackingChallengeDocument>(
            HackingChallengeRules.StreamId(breach.CharacterId), cancellationToken);
        return new BreachNodePage(
            [
                .. found.Skip((page - 1) * BreachRules.NodePageSize).Take(BreachRules.NodePageSize)
                    .Select(node => Describe(node, open, challenge))
            ],
            page, pageCount, found.Length);
    }

    public async Task<BreachNodeResult> FindOpenAsync(OpenBreach breach, Guid nodeId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return new BreachNodeResult(BreachNodeRefusal.BreachEnded);
        }

        return await reader.FindAsync(session, breach, nodeId, cancellationToken) switch
        {
            null => new BreachNodeResult(BreachNodeRefusal.NotFound),
            { } node when node.IsOpenIn(open) => Opened(node),
            _ => new BreachNodeResult(BreachNodeRefusal.NotOpen)
        };
    }

    public Task<BreachNodeResult> OpenAsync(OpenBreach breach, Guid nodeId, CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(() => TryOpenAsync(breach, nodeId, cancellationToken));

    private async Task<BreachNodeResult> TryOpenAsync(OpenBreach breach, Guid nodeId, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return new BreachNodeResult(BreachNodeRefusal.BreachEnded);
        }

        if (await reader.FindAsync(session, breach, nodeId, cancellationToken) is not { } node)
        {
            return new BreachNodeResult(BreachNodeRefusal.NotFound);
        }

        if (node.Level > 0 && !node.IsOpenIn(open))
        {
            return new BreachNodeResult(BreachNodeRefusal.Protected);
        }

        if (!await openings.TryAppendAsync(session, breach, node, challengeId: null, cancellationToken))
        {
            return new BreachNodeResult(BreachNodeRefusal.BreachEnded);
        }

        await session.SaveChangesAsync(cancellationToken);
        return Opened(node);
    }

    private static BreachNodeResult Opened(ReachableNode node) =>
        new(null, new BreachNode(node.NodeId, node.Kind, node.Label, node.Level, IsOpen: true));

    private BreachNode Describe(ReachableNode node, BreachDocument? breach, HackingChallengeDocument? challenge)
    {
        var isOpen = node.IsOpenIn(breach);
        return new BreachNode(node.NodeId, node.Kind, node.Label, node.Level, isOpen,
            isOpen || node.Level == 0
                ? null
                : challenge?.CooldownLeft(node.Kind.Target, node.NodeId, timeProvider.GetUtcNow()));
    }
}
