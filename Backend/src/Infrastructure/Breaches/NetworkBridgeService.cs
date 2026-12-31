using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class NetworkBridgeService(AttributedSessionFactory sessions) : INetworkBridgeService
{
    public async Task<IReadOnlyList<NetworkSummary>> GetReachableAsync(Guid networkId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var devices = await query.FindDevicesOfAsync(networkId, cancellationToken);
        Guid[] others = [.. devices.SelectMany(device => device.NetworkIds).Distinct().Where(id => id != networkId)];
        return others.Length == 0
            ? []
            :
            [
                .. (await query.LoadManyAsync<NetworkDocument>(cancellationToken, others))
                    .Where(network => network.IsEnabled)
                    .Select(network => network.ToSummary())
            ];
    }
}
