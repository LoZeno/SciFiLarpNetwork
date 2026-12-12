using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Networks;

/// <summary>
/// Reads the default network from the inline network documents, never from the network-default stream's own
/// snapshot: that one is projected asynchronously and can lag behind.
/// </summary>
internal static class DefaultNetworkQueries
{
    extension(IQuerySession session)
    {
        /// <summary>Every network marked default; normally one, but a store being repaired may hold more.</summary>
        public async Task<IReadOnlyList<Guid>> LoadDefaultNetworkIdsAsync(CancellationToken cancellationToken) =>
            await session.Query<NetworkDocument>()
                .Where(network => network.IsDefault)
                .Select(network => network.Id)
                .ToListAsync(cancellationToken);

        /// <returns>The default network, or <see langword="null"/> when there is none.</returns>
        public async Task<Guid?> LoadDefaultNetworkIdAsync(CancellationToken cancellationToken)
        {
            var defaultIds = await session.LoadDefaultNetworkIdsAsync(cancellationToken);
            return defaultIds.Count == 0 ? null : defaultIds[0];
        }
    }
}
