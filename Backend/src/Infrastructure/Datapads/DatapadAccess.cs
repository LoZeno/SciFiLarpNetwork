using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Identifiers;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>A datapad as one character meets it now: what is open to them, what shows a lock, and what stays hidden.</summary>
/// <param name="characterId">Whose own encryptions keep items open to them.</param>
/// <param name="recorded">What the character hacked in it; <see langword="null"/> when nothing.</param>
internal sealed class DatapadAccess(Guid characterId, DatapadDocument datapad, DatapadAccessDocument? recorded,
    DateTimeOffset now)
{
    private static readonly Guid StreamNamespace = new("0b6b8a1c-52f6-4e0d-9d4e-6a1f7c3e9b25");

    private readonly IReadOnlyDictionary<Guid, ContentNodeAccess> reached = ContentTreeAccess.Of(
        datapad.Id,
        characterId,
        DatapadLevelHistory.Of(datapad),
        [
            .. (recorded?.Hacks ?? []).Where(hack => hack.OpenUntilUtc > now)
                .Select(hack => new ContentNodeHack(hack.ItemId, hack.DatapadVersion))
        ]);

    public DatapadDocument Datapad => datapad;

    /// <summary>The stream of what one character hacks in one datapad.</summary>
    public static Guid StreamId(Guid characterId, Guid datapadId) =>
        NameBasedIds.Create(StreamNamespace, $"{characterId:D}/{datapadId:D}");

    /// <param name="itemId">The datapad itself, or a folder or file.</param>
    /// <returns><see langword="null"/> for something unknown, removed, or behind a lock.</returns>
    public ContentNodeAccess? Find(Guid itemId) => reached.GetValueOrDefault(itemId);

    public StoredDatapadFile? FindReadableFile(Guid fileId) =>
        Find(fileId) is { IsOpen: true } ? datapad.Files.FirstOrDefault(file => file.Id == fileId) : null;

    /// <summary>Whether others need a hack for the open item, so that a copy of it is less protected.</summary>
    public bool IsProtected(Guid itemId) => Find(itemId) is { IsOpen: true, EffectiveLevel: > 0 };

    /// <summary>Whether a won challenge, and not the character's own encryption, opens the item to them.</summary>
    public bool IsOpenedByHack(Guid itemId) =>
        IsProtected(itemId)
        && ContentTreeAccess.Of(datapad.Id, characterId, DatapadLevelHistory.Of(datapad), []).GetValueOrDefault(itemId)
            is not { IsOpen: true };

    public bool IsDecoded(Guid fileId) => recorded?.DecodedFileIds.Contains(fileId) == true;

    /// <summary>
    /// What an encryption of the open item covers. Something locked counts as one item at level 0, so the time tells neither its
    /// level nor what is inside it (SPEC-73).
    /// </summary>
    public EncryptionScope ScopeOf(EncryptableDatapadItem item)
    {
        if (item.Kind == HackingTarget.DatapadFile)
        {
            return EncryptionScope.OneItem(item.EffectiveLevel);
        }

        var isWhole = item.Id == datapad.Id;
        var levels = LevelsWithin(isWhole ? null : item.Id);
        return isWhole
            ? EncryptionScope.Whole(item.EffectiveLevel, levels)
            : EncryptionScope.Folder(item.EffectiveLevel, levels);
    }

    private List<int> LevelsWithin(Guid? folderId)
    {
        var children = DatapadTrees.CurrentNodes(datapad).ToLookup(node => node.ParentId);
        var levels = new List<int>();
        var pending = new Queue<Guid?>([folderId]);
        while (pending.TryDequeue(out var parentId))
        {
            foreach (var child in children[parentId])
            {
                if (Find(child.Id) is not { IsOpen: true } open)
                {
                    levels.Add(0);
                }
                else if (child.Kind == ContentNodeKind.Folder)
                {
                    pending.Enqueue(child.Id);
                }
                else
                {
                    levels.Add(open.EffectiveLevel);
                }
            }
        }

        return levels;
    }

    /// <returns>The item and everything in it that is open to the character.</returns>
    public Guid[] OpenItemsWithin(Guid itemId)
    {
        var children = DatapadTrees.CurrentNodes(datapad).ToLookup(node => node.ParentId, node => node.Id);
        var open = new List<Guid>();
        var pending = new Queue<Guid>([itemId]);
        while (pending.TryDequeue(out var id))
        {
            if (Find(id) is { IsOpen: true })
            {
                open.Add(id);
                foreach (var child in children[id == datapad.Id ? null : id])
                {
                    pending.Enqueue(child);
                }
            }
        }

        return [.. open];
    }
}
