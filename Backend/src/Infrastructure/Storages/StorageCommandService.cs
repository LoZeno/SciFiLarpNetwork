using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Decides the player's changes to their Storage by the shared tree rules; <see cref="StorageChanges"/> runs and commits
/// them. Each folder and file keeps the version of its own last change, which a change to it is checked against.
/// </summary>
internal sealed class StorageCommandService(
    StorageChanges changes,
    MediaReferences mediaReferences,
    IEncryptionRequestService encryptionRequests,
    TimeProvider timeProvider) : IStorageCommandService
{
    public Task<StorageResult<SavedStorageItem>> AddFolderAsync(StorageOwner owner, Guid requestId, NewStorageItem folder,
        CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, StorageAction.AddFolder, requestId, folder, addsItem: true,
            context => Task.FromResult(AddFolder(context, folder)), cancellationToken);

    public Task<StorageResult<SavedStorageItem>> RenameFolderAsync(StorageOwner owner, Guid requestId, Guid folderId,
        StorageItemEdit edit, CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, StorageAction.RenameFolder, requestId, new { folderId, edit }, addsItem: false,
            context => Task.FromResult(RenameFolder(context, folderId, edit)), cancellationToken);

    public Task<StorageResult<SavedStorageItem>> AddFileAsync(StorageOwner owner, Guid requestId, NewStorageItem file,
        CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, StorageAction.AddFile, requestId, file, addsItem: true,
            context => Task.FromResult(AddFile(context, file)), cancellationToken);

    public Task<StorageResult<SavedStorageItem>> EditFileAsync(StorageOwner owner, Guid requestId, Guid fileId,
        StorageItemEdit edit, CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, StorageAction.EditFile, requestId, new { fileId, edit }, addsItem: false,
            context => EditFileAsync(context, fileId, edit, cancellationToken), cancellationToken);

    public Task<StorageResult<SavedStorageItem>> MoveAsync(StorageOwner owner, StorageAction action, Guid requestId,
        Guid itemId, StorageItemMove move, CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, MoveAction(action), requestId,
            new { itemId, move = move with { Proof = null }, move.Proof?.EncryptionRequestId }, addsItem: false,
            context => MoveAsync(context, owner, action, itemId, move, cancellationToken), cancellationToken);

    public async Task<StorageResult<SavedStorageItem>> EncryptAsync(StorageOwner owner, StorageAction action, Guid requestId,
        Guid itemId, StorageItemEncryption encryption, CancellationToken cancellationToken = default)
    {
        var proof = encryption.Proof;
        var itemKind = EncryptedKind(action);
        var result = await changes.ChangeAsync(owner, action, requestId,
            new { itemId, proof.EncryptionRequestId, encryption.Levels }, addsItem: false,
            context => EncryptAsync(context, owner, itemKind, itemId, encryption, cancellationToken), cancellationToken);
        if (result.Outcome == StorageOutcome.NotFound)
        {
            await encryptionRequests.CancelAsync(
                new EncryptionOwner(owner.CharacterId, owner.NetworkId, proof.OwnerSessionId), proof.EncryptionRequestId,
                cancellationToken);
        }

        return result;
    }

    public Task<StorageResult<SavedStorageItem>> RemoveAsync(StorageOwner owner, StorageAction action, Guid requestId,
        Guid itemId, long expectedVersion, CancellationToken cancellationToken = default) =>
        changes.ChangeAsync(owner, RemoveAction(action), requestId, new { itemId, expectedVersion }, addsItem: false,
            context => Task.FromResult(Remove(context, action, itemId, expectedVersion)), cancellationToken);

    public Task<StorageResult<ClosedStorageRequest>> CloseRequestAsync(StorageOwner owner, StorageAction action,
        Guid requestId, CancellationToken cancellationToken = default) =>
        changes.CloseRequestAsync(owner, action, requestId, cancellationToken);

    private StorageDecision AddFolder(StorageContext context, NewStorageItem folder)
    {
        if (!ContentTree.IsValidName(folder.Name))
        {
            return StorageDecision.Refused(StorageOutcome.InvalidName);
        }

        var folderId = Guid.NewGuid();
        var name = folder.Name!.Trim();
        var normalizedName = ContentTree.Normalize(name);
        return Placement(context, new ContentNode(folderId, ContentNodeKind.Folder, folder.ParentFolderId, normalizedName, 0))
            ?? StorageDecision.Changed(folderId, new StorageFolderAdded(context.StreamId, folderId, folder.ParentFolderId,
                name, normalizedName, timeProvider.GetUtcNow()));
    }

    private StorageDecision RenameFolder(StorageContext context, Guid folderId, StorageItemEdit edit)
    {
        if (!ContentTree.IsValidName(edit.Name))
        {
            return StorageDecision.Refused(StorageOutcome.InvalidName);
        }

        if (Current(context.Storage, StorageAction.RenameFolder, folderId, edit.ExpectedVersion) is { } stale)
        {
            return stale;
        }

        var folder = StorageTrees.CurrentFolder(context.Storage, folderId)!;
        var name = edit.Name!.Trim();
        if (name == folder.Name)
        {
            return StorageDecision.Same(new SavedStorageItem(folderId, folder.Version));
        }

        var normalizedName = ContentTree.Normalize(name);
        return Placement(context, new ContentNode(folderId, ContentNodeKind.Folder, folder.ParentFolderId, normalizedName,
                   folder.EncryptionLevel))
               ?? StorageDecision.Changed(folderId, new StorageFolderRenamed(context.StreamId, folderId, name,
                   normalizedName, timeProvider.GetUtcNow()));
    }

    private StorageDecision AddFile(StorageContext context, NewStorageItem file)
    {
        if (!ContentTree.IsValidName(file.Name))
        {
            return StorageDecision.Refused(StorageOutcome.InvalidName);
        }

        if (StorageBodies.CheckWritten(file.Body, []).Problem is { } invalid)
        {
            return StorageDecision.Refused(invalid);
        }

        var fileId = Guid.NewGuid();
        var isSavedAtTheTop = StorageTrees.IsEncryptedFolder(context.Storage, file.ParentFolderId);
        var parentFolderId = isSavedAtTheTop ? null : file.ParentFolderId;
        var title = isSavedAtTheTop
            ? StorageRules.CopyTitle(file.Name!.Trim(), StorageTrees.TopNames(context.Storage))
            : file.Name!.Trim();
        var normalizedTitle = ContentTree.Normalize(title);
        return Placement(context, new ContentNode(fileId, ContentNodeKind.File, parentFolderId, normalizedTitle, 0))
            ?? StorageDecision.Changed(fileId, new StorageFileAdded(context.StreamId, fileId, parentFolderId, title,
                normalizedTitle, file.Body!, [], CopiedFrom: null, timeProvider.GetUtcNow()));
    }

    private async Task<StorageDecision> EditFileAsync(StorageContext context, Guid fileId, StorageItemEdit edit,
        CancellationToken cancellationToken)
    {
        if (!ContentTree.IsValidName(edit.Name))
        {
            return StorageDecision.Refused(StorageOutcome.InvalidName);
        }

        if (Current(context.Storage, StorageAction.EditFile, fileId, edit.ExpectedVersion) is { } stale)
        {
            return stale;
        }

        var file = StorageTrees.CurrentFile(context.Storage, fileId)!;
        var (invalid, embeds) = StorageBodies.CheckWritten(edit.Body, file.MediaIds);
        if (invalid is not null)
        {
            return StorageDecision.Refused(invalid.Value);
        }

        var title = edit.Name!.Trim();
        if (title == file.Title && edit.Body == file.Body)
        {
            return StorageDecision.Same(new SavedStorageItem(fileId, file.Version));
        }

        var normalizedTitle = ContentTree.Normalize(title);
        if (Placement(context, new ContentNode(fileId, ContentNodeKind.File, file.ParentFolderId, normalizedTitle,
                file.EncryptionLevel)) is { } refused)
        {
            return refused;
        }

        if (StorageBodies.PlacementOutcomes.Map(await mediaReferences.PlaceAsync(context.Session, MediaUser.PersonalFiles,
                fileId, embeds, file.MediaIds, cancellationToken)) is { } unplaced)
        {
            return StorageDecision.Refused(unplaced);
        }

        return StorageDecision.Changed(fileId, new StorageFileEdited(context.StreamId, fileId, title, normalizedTitle,
            edit.Body!, StorageBodies.MediaIds(embeds), timeProvider.GetUtcNow()));
    }

    private async Task<StorageDecision> MoveAsync(StorageContext context, StorageOwner owner, StorageAction action, Guid itemId,
        StorageItemMove move, CancellationToken cancellationToken)
    {
        var parentFolderId = move.ParentFolderId;
        if (Current(context.Storage, action, itemId, move.ExpectedVersion) is { } stale)
        {
            return stale;
        }

        var node = StorageTrees.CurrentNodes(context.Storage).Single(node => node.Id == itemId);
        if (node.ParentId == parentFolderId)
        {
            return StorageDecision.Same(new SavedStorageItem(itemId, VersionOf(context.Storage!, itemId)));
        }

        if (Placement(context, node with { ParentId = parentFolderId }) is { } refused)
        {
            return refused;
        }

        var levelBefore = StorageTrees.EffectiveLevels(context.Storage)[itemId];
        var levelAfter = StorageTrees.EffectiveLevelWith(context.Storage!, itemId,
            moved => moved with { ParentId = parentFolderId });
        if ((levelBefore, levelAfter) != (move.LevelBefore, move.LevelAfter))
        {
            return StorageDecision.Refused(StorageOutcome.EncryptionLevelsChanged);
        }

        return await UseEncryptionForMoveAsync(context, owner, itemId, move, cancellationToken) is { } refusal
            ? StorageDecision.Refused(refusal)
            : StorageDecision.Changed(itemId,
                new StorageItemMoved(context.StreamId, itemId, parentFolderId, timeProvider.GetUtcNow()));
    }

    /// <summary>Uses up the approved request of a move that needs one.</summary>
    /// <returns>Why the item cannot enter the folder, or <see langword="null"/> when it can.</returns>
    private async Task<StorageOutcome?> UseEncryptionForMoveAsync(StorageContext context, StorageOwner owner, Guid itemId,
        StorageItemMove move, CancellationToken cancellationToken)
    {
        var storage = context.Storage!;
        if (move.ParentFolderId is not { } folderId || !StorageTrees.NeedsEncryptionToMove(storage, itemId, folderId))
        {
            return null;
        }

        if (move.Proof is not { } proof)
        {
            return StorageOutcome.EncryptionNeeded;
        }

        var now = timeProvider.GetUtcNow();
        var approved = await context.Session.FetchApprovedAsync(proof, owner.CharacterId, owner.NetworkId,
            request => request.ItemId == itemId && request.DestinationFolderId == folderId, now, cancellationToken);
        if (approved?.Aggregate is not { Level: { } level } request)
        {
            return StorageOutcome.EncryptionProofInvalid;
        }

        if (StorageTrees.EffectiveLevels(storage)[folderId] > level
            || request.IsOutgrownBy(StorageTrees.ScopeOf(storage, itemId), level))
        {
            return StorageOutcome.EncryptionContentGrew;
        }

        approved.AppendOne(new EncryptionRequestUsed(request.Id, now));
        return null;
    }

    /// <summary>The encryption request is used up in the commit that saves the level, so it encrypts only once.</summary>
    private async Task<StorageDecision> EncryptAsync(StorageContext context, StorageOwner owner, EncryptedItemKind itemKind,
        Guid itemId, StorageItemEncryption encryption, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var approved = await context.Session.FetchApprovedAsync(encryption.Proof, owner.CharacterId, owner.NetworkId,
            request => request.ItemKind == itemKind && request.ItemId == itemId && request.DestinationFolderId is null, now,
            cancellationToken);
        if (approved?.Aggregate is not { HelperCharacterId: { } helperId, Level: { } level } request)
        {
            return StorageDecision.Refused(StorageOutcome.EncryptionProofInvalid);
        }

        if (StorageTrees.VersionOf(context.Storage, itemKind, itemId) is not { } version)
        {
            return StorageDecision.Refused(StorageOutcome.NotFound);
        }

        if (StorageTrees.CompareEncryption(context.Storage!, itemId, version, level) != encryption.Levels)
        {
            return StorageDecision.Refused(StorageOutcome.EncryptionLevelsChanged);
        }

        if (request.IsOutgrownBy(StorageTrees.ScopeOf(context.Storage!, itemId), level))
        {
            return StorageDecision.Refused(StorageOutcome.EncryptionContentGrew);
        }

        approved.AppendOne(new EncryptionRequestUsed(request.Id, now));
        return StorageDecision.Changed(itemId, itemKind == EncryptedItemKind.Storage
            ? await context.Session.StorageLevelChangedAsync(context.Storage!, level, new LevelHelp(helperId, request.Id), now,
                cancellationToken)
            : new StorageItemEncrypted(context.StreamId, itemId, level, helperId, request.Id, now));
    }

    private StorageDecision Remove(StorageContext context, StorageAction action, Guid itemId, long expectedVersion)
    {
        if (Current(context.Storage, action, itemId, expectedVersion) is { } stale)
        {
            return stale;
        }

        if (action == StorageAction.RemoveFile)
        {
            return StorageDecision.Changed(itemId, new StorageFileRemoved(context.StreamId, itemId, timeProvider.GetUtcNow()));
        }

        return ContentTree.CheckRemoval(StorageTrees.CurrentNodes(context.Storage), itemId) != ContentTreeProblem.None
            ? StorageDecision.Refused(StorageOutcome.FolderNotEmpty)
            : StorageDecision.Changed(itemId, new StorageFolderRemoved(context.StreamId, itemId, timeProvider.GetUtcNow()));
    }

    /// <summary>
    /// Checks that the folder or file the action is about is current and unchanged since it was read. One removed, or
    /// changed, since then was changed on another device; one the Storage never had, or removed before the ones it
    /// remembers (<see cref="StorageRules.RemovedIdsKept"/>), is not found.
    /// </summary>
    /// <returns>The refusal, or <see langword="null"/> when the item can be changed.</returns>
    private static StorageDecision? Current(StorageDocument? storage, StorageAction action, Guid itemId, long expectedVersion)
    {
        var isFolder = action is StorageAction.RenameFolder or StorageAction.MoveFolder or StorageAction.RemoveFolder;
        long? currentVersion = isFolder
            ? StorageTrees.CurrentFolder(storage, itemId)?.Version
            : StorageTrees.CurrentFile(storage, itemId)?.Version;
        if (currentVersion == expectedVersion)
        {
            return null;
        }

        var isKnown = currentVersion is not null || (isFolder
            ? storage?.RemovedFolderIds.Contains(itemId) == true
            : storage?.RemovedFileIds.Contains(itemId) == true);
        return StorageDecision.Refused(isKnown ? StorageOutcome.ChangedSinceRead : StorageOutcome.NotFound);
    }

    /// <returns>The refusal when the tree rules do not let the node be placed, or <see langword="null"/>.</returns>
    public static StorageDecision? Placement(StorageContext context, ContentNode placed) =>
        ContentTree.CheckPlacement(StorageTrees.CurrentNodes(context.Storage), placed) switch
        {
            ContentTreeProblem.None => null,
            ContentTreeProblem.UnknownFolder => StorageDecision.Refused(StorageOutcome.UnknownFolder),
            ContentTreeProblem.NameAlreadyUsed => StorageDecision.Refused(StorageOutcome.NameUsedInFolder),
            ContentTreeProblem.MoveIntoItself => StorageDecision.Refused(StorageOutcome.MoveIntoItself),
            ContentTreeProblem.TooManyNodes => StorageDecision.Refused(StorageOutcome.StorageFull),
            var problem => throw new ArgumentOutOfRangeException(nameof(placed), problem, "Not a placement problem.")
        };

    private static long VersionOf(StorageDocument storage, Guid itemId) =>
        StorageTrees.CurrentFolder(storage, itemId)?.Version ?? StorageTrees.CurrentFile(storage, itemId)!.Version;

    private static StorageAction MoveAction(StorageAction action) =>
        action is StorageAction.MoveFolder or StorageAction.MoveFile
            ? action
            : throw new ArgumentOutOfRangeException(nameof(action), action, "Not a move.");

    private static EncryptedItemKind EncryptedKind(StorageAction action) =>
        action switch
        {
            StorageAction.EncryptFolder => EncryptedItemKind.Folder,
            StorageAction.EncryptFile => EncryptedItemKind.File,
            StorageAction.EncryptStorage => EncryptedItemKind.Storage,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not an encryption.")
        };

    private static StorageAction RemoveAction(StorageAction action) =>
        action is StorageAction.RemoveFolder or StorageAction.RemoveFile
            ? action
            : throw new ArgumentOutOfRangeException(nameof(action), action, "Not a removal.");
}
