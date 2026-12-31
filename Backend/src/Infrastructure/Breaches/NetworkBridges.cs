using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>What challenges through a bridge need to know (SPEC-50).</summary>
internal static class NetworkBridges
{
    extension(IQuerySession session)
    {
        public Task<IReadOnlyList<DeviceDocument>> FindDevicesOfAsync(Guid networkId, CancellationToken cancellationToken) =>
            session.Query<DeviceDocument>()
                .Where(device => device.NetworkIds.Contains(networkId))
                .ToListAsync(cancellationToken);

        /// <returns>Whether a registered device has both networks, and the one to hack is enabled.</returns>
        public async Task<bool> HasBridgeAsync(Guid fromNetworkId, Guid toNetworkId, CancellationToken cancellationToken) =>
            fromNetworkId != toNetworkId
            && await session.LoadAsync<NetworkDocument>(toNetworkId, cancellationToken) is { IsEnabled: true }
            && (await session.FindDevicesOfAsync(fromNetworkId, cancellationToken))
                .Any(device => device.NetworkIds.Contains(toNetworkId));
    }

    extension(ChallengeActor actor)
    {
        /// <returns>The two networks of the bridge that the challenge goes through; <see langword="null"/> for one that needs
        /// none.</returns>
        public (Guid FromNetworkId, Guid ToNetworkId)? BridgeTo(ChallengeStart start) =>
            actor.SignedInNetworkId is not { } from ? null
            : start.Target == HackingTarget.Network ? (from, start.TargetId)
            : start.Target.IsInsideBreach && actor is { BreachId: not null, NetworkId: { } breached } ? (from, breached)
            : null;
    }

    extension(ChallengeTargetState state)
    {
        /// <summary>
        /// Whether the target is still closed. What needs no challenge inside a network is open through a bridge too, but a
        /// network without protection is not.
        /// </summary>
        public bool IsClosed(HackingTarget target) =>
            target == HackingTarget.Network ? !state.IsOpen : state.Level > 0 || state.Bonus > 0;

        public ChallengeTargetState ThroughBridge(int remoteBonus) =>
            state with { Bonus = state.Bonus + remoteBonus, RemoteBonus = remoteBonus };
    }
}
