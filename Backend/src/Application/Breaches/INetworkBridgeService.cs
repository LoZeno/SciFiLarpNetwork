using SciFiLarpNetwork.Backend.Application.Networks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// Which networks a hacker can reach from the one they are signed in to (SPEC-50): the enabled ones that share a registered
/// device with it, which need not be the hacker's.
/// </summary>
public interface INetworkBridgeService
{
    Task<IReadOnlyList<NetworkSummary>> GetReachableAsync(Guid networkId, CancellationToken cancellationToken = default);
}
