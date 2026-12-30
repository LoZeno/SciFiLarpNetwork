using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>Reads the Storages a hacker has open, in the session of the caller's own work.</summary>
internal sealed class BreachStorageReader(BreachNodeReader nodes)
{
    /// <returns>Every Storage that is open in the breach right now; none when the breach has ended.</returns>
    public async Task<IReadOnlyList<BreachStorageAccess>> ListOpenAsync(IQuerySession session, OpenBreach breach,
        CancellationToken cancellationToken)
    {
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return [];
        }

        var openNodes = (await nodes.ListAsync(session, breach, cancellationToken))
            .Where(node => node.Kind == BreachNodeKind.Storage && node.IsOpenIn(open))
            .ToDictionary(node => node.NodeId);
        return await LoadAsync(session, open, openNodes, cancellationToken);
    }

    /// <returns>The open Storage that shows the folder or file; <see langword="null"/> when none does.</returns>
    public async Task<BreachStorageAccess?> FindHolderAsync(IQuerySession session, OpenBreach breach, Guid itemId,
        CancellationToken cancellationToken) =>
        (await ListOpenAsync(session, breach, cancellationToken)).FirstOrDefault(access => access.Find(itemId) is not null);

    /// <returns>The Storage when it is open, or else why it is not.</returns>
    public async Task<(BreachNodeRefusal? Refusal, BreachStorageAccess? Access)> FindAsync(IQuerySession session,
        OpenBreach breach, Guid nodeId, CancellationToken cancellationToken)
    {
        if (await session.FindOpenBreachAsync(breach, cancellationToken) is not { } open)
        {
            return (BreachNodeRefusal.BreachEnded, null);
        }

        if (await nodes.FindAsync(session, breach, nodeId, cancellationToken) is not { Kind: BreachNodeKind.Storage } node)
        {
            return (BreachNodeRefusal.NotFound, null);
        }

        if (!node.IsOpenIn(open))
        {
            return (BreachNodeRefusal.NotOpen, null);
        }

        var openNodes = new Dictionary<Guid, ReachableNode> { [nodeId] = node };
        return await LoadAsync(session, open, openNodes, cancellationToken) is [var access]
            ? (null, access)
            : (BreachNodeRefusal.NotFound, null);
    }

    private static async Task<IReadOnlyList<BreachStorageAccess>> LoadAsync(IQuerySession session, BreachDocument open,
        Dictionary<Guid, ReachableNode> openNodes, CancellationToken cancellationToken)
    {
        if (openNodes.Count == 0)
        {
            return [];
        }

        Guid[] storageIds = [.. openNodes.Keys];
        var storages = await session.Query<StorageDocument>()
            .Where(storage => storage.StorageId.IsOneOf(storageIds))
            .ToListAsync(cancellationToken);
        return [.. storages.Select(storage => new BreachStorageAccess(openNodes[storage.StorageId], storage, open))];
    }
}
