using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>Reads the Storages a hacker has open, in the session of the caller's own work.</summary>
internal sealed class BreachStorageReader(BreachNodeReader nodes)
{
    /// <returns>The open Storages with a current file that uses the library media, also when that file is locked.</returns>
    public Task<IReadOnlyList<BreachStorageAccess>> ListOpenWithMediaAsync(IQuerySession session, OpenBreach breach,
        Guid mediaId, CancellationToken cancellationToken) =>
        ListOpenAsync(session, breach,
            session.Query<StorageDocument>().Where(storage => storage.MediaIds.Contains(mediaId)), cancellationToken);

    /// <returns>The open Storage that shows the folder or file; <see langword="null"/> when none does.</returns>
    public async Task<BreachStorageAccess?> FindHolderAsync(IQuerySession session, OpenBreach breach, Guid itemId,
        CancellationToken cancellationToken) =>
        (await ListOpenAsync(session, breach, session.Query<StorageDocument>(), cancellationToken))
        .FirstOrDefault(access => access.Find(itemId) is not null);

    /// <returns>The Storage when it is open, or else why it is not.</returns>
    public async Task<(BreachNodeRefusal? Refusal, BreachStorageAccess? Access)> FindAsync(IQuerySession session,
        OpenBreach breach, Guid nodeId, CancellationToken cancellationToken)
    {
        var (refusal, found) = await nodes.FindOpenAsync(session, breach, nodeId, BreachNodeKind.Storage, cancellationToken);
        if (found is null)
        {
            return (refusal, null);
        }

        return await LoadAsync(session.Query<StorageDocument>(), [found], cancellationToken) is [var access]
            ? (null, access)
            : (BreachNodeRefusal.NotFound, null);
    }

    /// <returns>Those of the candidates that are open in the breach right now; none when the breach has ended.</returns>
    private async Task<IReadOnlyList<BreachStorageAccess>> ListOpenAsync(IQuerySession session, OpenBreach breach,
        IQueryable<StorageDocument> candidates, CancellationToken cancellationToken) =>
        await LoadAsync(candidates, await nodes.ListOpenAsync(session, breach, BreachNodeKind.Storage, cancellationToken),
            cancellationToken);

    private static async Task<IReadOnlyList<BreachStorageAccess>> LoadAsync(IQueryable<StorageDocument> candidates,
        IReadOnlyList<OpenNode> openNodes, CancellationToken cancellationToken)
    {
        if (openNodes.Count == 0)
        {
            return [];
        }

        var openById = openNodes.ToDictionary(open => open.Node.NodeId);
        Guid[] storageIds = [.. openById.Keys];
        var storages = await candidates
            .Where(storage => storage.StorageId.IsOneOf(storageIds))
            .ToListAsync(cancellationToken);
        return
        [
            .. storages.Select(storage =>
                new BreachStorageAccess(openById[storage.StorageId].Node, storage, openById[storage.StorageId].Breach))
        ];
    }
}
