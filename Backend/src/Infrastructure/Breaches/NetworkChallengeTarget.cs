using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>The network of a hacking session. Only that session reaches it; a success starts the breach.</summary>
internal sealed class NetworkChallengeTarget(BreachStarts breaches) : IChallengeTarget
{
    public HackingTarget Kind => HackingTarget.Network;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken)
    {
        if (await LoadAsync(session, actor, targetId, cancellationToken) is not var (hacking, network))
        {
            return null;
        }

        var breach = await session.LoadAsync<BreachDocument>(
            BreachRules.StreamId(hacking.CharacterId, hacking.NetworkId), cancellationToken);
        return new ChallengeTargetState(network.Name, breach.IsOpenIn(hacking.Id) ? 0 : network.ProtectionLevel);
    }

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        WonChallenge? won, CancellationToken cancellationToken)
    {
        var stream = await session.Events.FetchForWriting<HackingSessionDocument>(actor.CharacterSessionId, cancellationToken);
        if (stream.Aggregate is { } hacking
            && hacking.NetworkId == targetId
            && await session.LoadAsync<NetworkDocument>(targetId, cancellationToken) is { } network
            && await breaches.AppendAsync(session, hacking, network, won?.ChallengeId, cancellationToken) is { } started)
        {
            stream.AppendOne(new HackingSessionBreached(hacking.Id, started.BreachId, started.OccurredAtUtc));
        }
    }

    private static async Task<(HackingSessionDocument Hacking, NetworkDocument Network)?> LoadAsync(IQuerySession session,
        ChallengeActor actor, Guid networkId, CancellationToken cancellationToken) =>
        await session.LoadAsync<HackingSessionDocument>(actor.CharacterSessionId, cancellationToken) is { } hacking
        && hacking.NetworkId == networkId
        && await session.LoadAsync<NetworkDocument>(networkId, cancellationToken) is { } network
            ? (hacking, network)
            : null;
}
