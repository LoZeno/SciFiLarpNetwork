using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// A removed file keeps no text in the datapad document, so its text comes from the last event that wrote it. The restored
/// event carries every value again, and the media still in the library learn that the file uses them.
/// </summary>
internal sealed class DatapadRestoreService(
    AttributedSessionFactory sessions,
    DatapadChanges changes,
    MediaReferences mediaReferences,
    TimeProvider timeProvider) : IDatapadRestoreService
{
    public async Task<DeletedDatapadItems?> GetDeletedItemsAsync(Guid datapadId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.LoadAsync<DatapadDocument>(datapadId, cancellationToken) is not { } datapad)
        {
            return null;
        }

        var items = RemovedItems(datapad).OrderByDescending(item => item.Version).ToArray();
        var administrators = await AdministratorNames.LoadAsync(session,
            items.Select(item => item.Removal.AdministratorId), cancellationToken);
        Guid[] characterIds = [.. items.Select(item => item.Removal.CharacterId).OfType<Guid>().Distinct()];
        var characters = (await session.LoadManyAsync<CharacterDocument>(cancellationToken, characterIds))
            .ToDictionary(character => character.Id, character => character.Name);
        return new DeletedDatapadItems(datapadId,
        [
            .. items.Select(item => new DeletedDatapadItem(
                item.Node.Id,
                item.Node.Kind == ContentNodeKind.Folder,
                item.Node.ParentId,
                item.Name,
                item.Node.Level,
                item.Removal.EffectiveLevel,
                DatapadTrees.EffectiveLevel(datapad, Destination(datapad, item)),
                item.CreatedAtUtc,
                item.Removal.RemovedAtUtc,
                item.Removal.CharacterId is { } characterId ? characters.GetValueOrDefault(characterId) : null,
                administrators.Describe(item.Removal.AdministratorId),
                item.Version))
        ]);
    }

    public Task<DatapadResult<DatapadDetails>> RestoreAsync(Guid datapadId, Guid itemId, long expectedVersion,
        int? confirmedLevel, CancellationToken cancellationToken = default) =>
        changes.RunAsync(datapadId, async (session, stream, datapad) =>
        {
            if (RemovedItems(datapad).FirstOrDefault(item => item.Node.Id == itemId) is not { } removed)
            {
                return Failure(DatapadTrees.CurrentNodes(datapad).Any(node => node.Id == itemId)
                    ? DatapadOutcome.ConcurrentChange
                    : DatapadOutcome.NotFound);
            }

            if (removed.Version != expectedVersion)
            {
                return Failure(DatapadOutcome.ConcurrentChange);
            }

            var destination = Destination(datapad, removed);
            var name = FreeName(datapad, destination.ParentId, removed.Name);
            var placed = destination with { NormalizedName = ContentTree.Normalize(name) };
            if (DatapadChanges.ToOutcome(ContentTree.CheckPlacement(DatapadTrees.CurrentNodes(datapad), placed)) is { } refused)
            {
                return Failure(refused);
            }

            var level = DatapadTrees.EffectiveLevel(datapad, placed);
            if (level < removed.Removal.EffectiveLevel && level != confirmedLevel)
            {
                return Failure(DatapadOutcome.RestoreLowersLevel);
            }

            stream.AppendOne(placed.Kind == ContentNodeKind.Folder
                ? new DatapadFolderRestored(datapadId, itemId, placed.ParentId, name, placed.NormalizedName, placed.Level,
                    timeProvider.GetUtcNow())
                : await FileRestoredAsync(session, datapadId, placed, name, removed.Version, cancellationToken));
            return null;
        }, cancellationToken);

    private async Task<DatapadFileRestored> FileRestoredAsync(IDocumentSession session, Guid datapadId, ContentNode placed,
        string title, long removedVersion, CancellationToken cancellationToken)
    {
        var body = await LastBodyAsync(session, datapadId, placed.Id, removedVersion, cancellationToken);
        var media = await mediaReferences.PlaceAvailableAsync(session, MediaUser.Datapads, placed.Id,
            ContentBodyMedia.MediaIds(ContentMarkdown.Parse(body)), cancellationToken);
        return new DatapadFileRestored(datapadId, placed.Id, placed.ParentId, title, placed.NormalizedName, body, placed.Level,
            media, timeProvider.GetUtcNow());
    }

    private static async Task<string> LastBodyAsync(IQuerySession session, Guid datapadId, Guid fileId, long removedVersion,
        CancellationToken cancellationToken) =>
        (await session.Events.FetchStreamAsync(datapadId, version: removedVersion, token: cancellationToken))
            .Select(stored => stored.Data switch
            {
                DatapadFileAdded added when added.FileId == fileId => added.Body,
                DatapadFileEdited edited when edited.FileId == fileId => edited.Body,
                DatapadFileRestored restored when restored.FileId == fileId => restored.Body,
                _ => null
            })
            .Last(body => body is not null)!;

    /// <summary>The removed item where a restore puts it: in its folder, or at the top when that is gone.</summary>
    private static ContentNode Destination(DatapadDocument datapad, RemovedItem item) =>
        datapad.Folders.Any(folder => folder.Id == item.Node.ParentId && !folder.IsRemoved)
            ? item.Node
            : item.Node with { ParentId = null };

    private static string FreeName(DatapadDocument datapad, Guid? folderId, string name) =>
        StorageRules.CopyTitle(name, DatapadTrees.CurrentNodes(datapad)
            .Where(node => node.ParentId == folderId)
            .Select(node => node.NormalizedName)
            .ToHashSet(StringComparer.Ordinal));

    private static IEnumerable<RemovedItem> RemovedItems(DatapadDocument datapad) =>
    [
        .. datapad.Folders.Where(folder => folder is { IsRemoved: true, Removal: not null }).Select(folder =>
            new RemovedItem(DatapadTrees.ToNode(folder), folder.Name, folder.CreatedAtUtc, folder.Removal!, folder.Version)),
        .. datapad.Files.Where(file => file is { IsRemoved: true, Removal: not null }).Select(file =>
            new RemovedItem(DatapadTrees.ToNode(file), file.Title, file.CreatedAtUtc, file.Removal!, file.Version))
    ];

    private static DatapadResult<DatapadDetails> Failure(DatapadOutcome outcome) =>
        DatapadResult<DatapadDetails>.Failure(outcome);

    /// <param name="Version">The version of the removal, which is the item's last change.</param>
    private sealed record RemovedItem(
        ContentNode Node,
        string Name,
        DateTimeOffset CreatedAtUtc,
        StoredDatapadRemoval Removal,
        long Version);
}
