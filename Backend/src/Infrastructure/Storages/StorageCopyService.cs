using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Media;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Saves a copy to the top folder of the Storage. Its title is worked out on the Storage as it is when the copy commits,
/// so two copies of one title saved at the same moment take different suffixes. The copy tells its media it now uses
/// them, so a game master cannot remove a picture a copy shows.
/// </summary>
internal sealed class StorageCopyService(
    StorageChanges changes,
    MediaReferences mediaReferences,
    TimeProvider timeProvider) : IStorageCopyService
{
    public Task<StorageResult<SavedStorageItem>> CopyAsync(StorageOwner owner, Guid requestId, StorageCopy copy,
        CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, StorageAction.Copy, requestId, copy.Source, addsItem: true,
            context => DecideAsync(context, copy, cancellationToken), cancellationToken);

    private async Task<StorageDecision> DecideAsync(StorageContext context, StorageCopy copy,
        CancellationToken cancellationToken)
    {
        if ((context.Storage?.ProtectionLevel ?? 0) < copy.LowestStorageLevel)
        {
            return StorageDecision.Refused(StorageOutcome.CopyLessProtected);
        }

        var (invalid, embeds) = StorageBodies.CheckCopied(copy.Body);
        if (invalid is not null)
        {
            return StorageDecision.Refused(invalid.Value);
        }

        var topNames = StorageTrees.CurrentNodes(context.Storage)
            .Where(node => node.ParentId is null)
            .Select(node => node.NormalizedName)
            .ToHashSet(StringComparer.Ordinal);
        var title = StorageRules.CopyTitle(copy.Title, topNames);
        if (!ContentTree.IsValidName(title))
        {
            return StorageDecision.Refused(StorageOutcome.InvalidName);
        }

        var fileId = Guid.NewGuid();
        var normalizedTitle = ContentTree.Normalize(title);
        if (StorageCommandService.Placement(context,
                new ContentNode(fileId, ContentNodeKind.File, null, normalizedTitle, 0)) is { } refused)
        {
            return refused;
        }

        if (StorageBodies.PlacementOutcomes.Map(await mediaReferences.PlaceAsync(context.Session, MediaUser.PersonalFiles,
                fileId, embeds, [], cancellationToken)) is { } unplaced)
        {
            return StorageDecision.Refused(unplaced);
        }

        return StorageDecision.Changed(fileId, new StorageFileAdded(context.StreamId, fileId, null, title, normalizedTitle,
            copy.Body, StorageBodies.MediaIds(embeds), copy.Source, timeProvider.GetUtcNow()));
    }
}
