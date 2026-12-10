using Marten;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

/// <summary>Checks the networks a device command names: at least one, none repeated, each known and enabled.</summary>
internal static class DeviceNetworkChecks
{
    extension(IQuerySession session)
    {
        public async Task<DeviceOutcome> CheckSelectedNetworksAsync(
            IReadOnlyList<Guid> networkIds,
            CancellationToken cancellationToken)
        {
            if (networkIds.Count == 0)
            {
                return DeviceOutcome.NoNetworkSelected;
            }

            if (networkIds.Distinct().Count() != networkIds.Count)
            {
                return DeviceOutcome.DuplicateNetwork;
            }

            var networks = await session.LoadManyAsync<NetworkDocument>(cancellationToken, networkIds);
            return networks.Count == networkIds.Count && networks.All(network => network.IsEnabled)
                ? DeviceOutcome.Succeeded
                : DeviceOutcome.NetworkUnavailable;
        }

        /// <returns>The networks of <paramref name="networkIds"/> that still exist and are enabled, in the same order.</returns>
        public async Task<IReadOnlyList<Guid>> LoadEnabledNetworkIdsAsync(
            IReadOnlyList<Guid> networkIds,
            CancellationToken cancellationToken)
        {
            if (networkIds.Count == 0)
            {
                return [];
            }

            var enabled = (await session.LoadManyAsync<NetworkDocument>(cancellationToken, networkIds))
                .Where(network => network.IsEnabled)
                .Select(network => network.Id)
                .ToHashSet();
            return [.. networkIds.Where(enabled.Contains)];
        }

        public async Task<IReadOnlyList<Guid>> LoadDisabledNetworkIdsAsync(
            IReadOnlyList<Guid> networkIds,
            CancellationToken cancellationToken)
        {
            if (networkIds.Count == 0)
            {
                return [];
            }

            var networks = await session.LoadManyAsync<NetworkDocument>(cancellationToken, networkIds);
            return networks.Where(network => !network.IsEnabled).Select(network => network.Id).ToArray();
        }
    }
}
