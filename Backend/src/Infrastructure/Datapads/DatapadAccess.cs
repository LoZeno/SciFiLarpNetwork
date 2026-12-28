using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Identifiers;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>A datapad as one character meets it now: what is open to them, what shows a lock, and what stays hidden.</summary>
/// <param name="recorded">What the character hacked in it; <see langword="null"/> when nothing.</param>
internal sealed class DatapadAccess(DatapadDocument datapad, DatapadAccessDocument? recorded, DateTimeOffset now)
{
    private static readonly Guid StreamNamespace = new("0b6b8a1c-52f6-4e0d-9d4e-6a1f7c3e9b25");

    private readonly IReadOnlyDictionary<Guid, ContentNodeAccess> reached = ContentTreeAccess.Of(
        datapad.Id,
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

    /// <summary>Whether only a won challenge opens the item to the character.</summary>
    public bool IsHacked(Guid itemId) => Find(itemId) is { IsOpen: true, EffectiveLevel: > 0 };

    public bool IsDecoded(Guid fileId) => recorded?.DecodedFileIds.Contains(fileId) == true;
}
