using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A Storage as a hacker meets it now: what is open to them, what shows a lock, and what stays hidden.</summary>
internal sealed class BreachStorageAccess(ReachableNode node, StorageDocument storage, BreachDocument breach)
{
    private readonly IReadOnlyDictionary<Guid, ContentNodeAccess> reached = ContentTreeAccess.Of(
        storage.StorageId,
        breach.CharacterId,
        StorageLevelHistory.Of(storage),
        [
            // An opening stored without its version counts from the raise it got past.
            .. breach.OpenedNodes.Where(opened => opened.NodeId == storage.StorageId).Select(opened =>
                new ContentNodeHack(storage.StorageId, Math.Max(opened.Version, opened.LevelRaisedVersion))),
            .. breach.OpenedItems.Where(opened => opened.IsHacked).Select(opened =>
                new ContentNodeHack(opened.ItemId, opened.NodeVersion))
        ]);

    public ReachableNode Node => node;

    public StorageDocument Storage => storage;

    /// <param name="itemId">A folder or file.</param>
    /// <returns><see langword="null"/> for something unknown, removed, or behind a lock.</returns>
    public ContentNodeAccess? Find(Guid itemId) => reached.GetValueOrDefault(itemId);

    public StoredStorageFile? FindReadableFile(Guid fileId) =>
        Find(fileId) is { IsOpen: true } ? StorageTrees.CurrentFile(storage, fileId) : null;

    /// <summary>Whether the hacker reads the open file for the first time after a challenge on the way to it.</summary>
    public bool IsDecodingDue(Guid fileId) =>
        Find(fileId) is { IsOpen: true, EffectiveLevel: > 0 } && !breach.DecodedItemIds.Contains(fileId);

    /// <returns><see langword="null"/> when the item is of another kind, or the hacker cannot see it.</returns>
    public BreachedItem? Describe(HackingTarget target, Guid itemId)
    {
        var name = target == HackingTarget.PersonalFolder
            ? StorageTrees.CurrentFolder(storage, itemId)?.Name
            : StorageTrees.CurrentFile(storage, itemId)?.Title;
        return name is not null && Find(itemId) is { } access
            ? new BreachedItem(target, itemId, node.NodeId, node.Label, name, $"{name} · {node.TargetName}", access.Level)
            : null;
    }
}
