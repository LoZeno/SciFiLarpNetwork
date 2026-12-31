using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The network of a hacking session, which only that session reaches; or, for a signed-in character who may hack remotely,
/// another network (SPEC-50). A success starts the breach.
/// </summary>
internal sealed class NetworkChallengeTarget(
    BreachStarts breaches,
    RemoteBreachStarts remoteBreaches,
    ICharacterGameFlagService gameFlags,
    TimeProvider timeProvider) : IChallengeTarget
{
    public HackingTarget Kind => HackingTarget.Network;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken)
    {
        if (actor.SignedInNetworkId is { } signedInNetworkId)
        {
            return await FindRemoteAsync(session, actor, signedInNetworkId, targetId, cancellationToken);
        }

        if (await LoadAsync(session, actor, targetId, cancellationToken) is not var (hacking, network))
        {
            return null;
        }

        var breach = await session.LoadAsync<BreachDocument>(
            BreachRules.StreamId(hacking.CharacterId, hacking.NetworkId), cancellationToken);
        return StateOf(network, breach.IsOpenIn(hacking.Id));
    }

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        WonChallenge? won, CancellationToken cancellationToken)
    {
        if (state.IsOpen || await session.LoadAsync<NetworkDocument>(targetId, cancellationToken) is not { } network)
        {
            return;
        }

        if (actor.SignedInNetworkId is not null)
        {
            await remoteBreaches.AppendAsync(session, actor, network, won?.ChallengeId, cancellationToken);
            return;
        }

        var stream = await session.Events.FetchForWriting<HackingSessionDocument>(actor.CharacterSessionId, cancellationToken);
        if (stream.Aggregate is { } hacking
            && hacking.NetworkId == targetId
            && await breaches.AppendAsync(session, hacking, network, won?.ChallengeId, cancellationToken) is { } started)
        {
            stream.AppendOne(new HackingSessionBreached(hacking.Id, started.BreachId, started.OccurredAtUtc));
        }
    }

    /// <summary>
    /// The bridge itself is checked only when a challenge starts. A network that does not exist, is disabled or is the
    /// character's own is refused as one without a bridge, so that nobody learns which networks there are.
    /// </summary>
    private async Task<ChallengeTargetState?> FindRemoteAsync(IQuerySession session, ChallengeActor actor,
        Guid signedInNetworkId, Guid networkId, CancellationToken cancellationToken)
    {
        if (await session.LoadAsync<CharacterSessionDocument>(actor.CharacterSessionId, cancellationToken) is null)
        {
            return null;
        }

        if (!(await gameFlags.GetGameFlagsAsync(actor.CharacterId, cancellationToken)).Contains(GameFlag.GivesRemoteHacking))
        {
            return Refused(ChallengeRefusal.RemoteHackingNotAllowed);
        }

        return networkId != signedInNetworkId
               && await session.LoadAsync<NetworkDocument>(networkId, cancellationToken) is { IsEnabled: true } network
            ? StateOf(network, await IsOpenAsync(session, actor.CharacterSessionId, networkId, cancellationToken))
            : Refused(ChallengeRefusal.BridgeGone);
    }

    private async Task<bool> IsOpenAsync(IQuerySession session, Guid characterSessionId, Guid networkId,
        CancellationToken cancellationToken) =>
        await session.FindRemoteSessionAsync(characterSessionId, cancellationToken) is { } remote
        && remote.NetworkId == networkId
        && await session.FindHackingSessionEndAsync(remote.Id, cancellationToken) > timeProvider.GetUtcNow();

    private static ChallengeTargetState StateOf(NetworkDocument network, bool isOpen) =>
        new(network.Name, isOpen ? 0 : network.ProtectionLevel) { IsOpen = isOpen };

    private static ChallengeTargetState Refused(ChallengeRefusal refusal) => new("", Level: 0, Refusal: refusal);

    private static async Task<(HackingSessionDocument Hacking, NetworkDocument Network)?> LoadAsync(IQuerySession session,
        ChallengeActor actor, Guid networkId, CancellationToken cancellationToken) =>
        await session.LoadAsync<HackingSessionDocument>(actor.CharacterSessionId, cancellationToken) is { } hacking
        && hacking.NetworkId == networkId
        && await session.LoadAsync<NetworkDocument>(networkId, cancellationToken) is { } network
            ? (hacking, network)
            : null;
}
