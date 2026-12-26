using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>The player's own changes to their Storage, by the shared tree rules (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageCommandServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    private IStorageCommandService Commands => data.Commands;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AddedFolderIsInTheTreeWithItsTrimmedName()
    {
        var owner = await data.OwnerAsync();

        var saved = await data.FolderAsync(owner, "  Notes ");

        var folder = Assert.Single((await data.TreeAsync(owner)).Folders);
        Assert.Equal((saved.ItemId, "Notes", 0, saved.Version), (folder.FolderId, folder.Name, folder.EncryptionLevel, folder.Version));
    }

    [Fact]
    public async Task AddedFileIsInsideItsFolder()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);

        var file = await data.FileAsync(owner, parentFolderId: folder.ItemId);

        Assert.Equal(folder.ItemId, Assert.Single((await data.TreeAsync(owner)).Files, item => item.FileId == file.ItemId).ParentFolderId);
    }

    [Fact]
    public async Task EmptyRequestIdIsRefused()
    {
        var owner = await data.OwnerAsync();

        var result = await Commands.AddFolderAsync(owner, Guid.Empty, new NewStorageItem(null, "Notes"), Token);

        Assert.Equal(StorageOutcome.InvalidRequestId, result.Outcome);
    }

    [Fact]
    public async Task NameUsedInTheFolderIsRefusedWhateverItsCase()
    {
        var owner = await data.OwnerAsync();
        await data.FolderAsync(owner, "Notes");

        var result = await Commands.AddFileAsync(owner, Guid.NewGuid(), new NewStorageItem(null, "NOTES", "Text"), Token);

        Assert.Equal(StorageOutcome.NameUsedInFolder, result.Outcome);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankNameIsRefused(string name)
    {
        var owner = await data.OwnerAsync();

        var result = await Commands.AddFolderAsync(owner, Guid.NewGuid(), new NewStorageItem(null, name), Token);

        Assert.Equal(StorageOutcome.InvalidName, result.Outcome);
    }

    [Fact]
    public async Task UnknownFolderIsRefused()
    {
        var owner = await data.OwnerAsync();

        var result = await Commands.AddFolderAsync(owner, Guid.NewGuid(), new NewStorageItem(Guid.NewGuid(), "Notes"), Token);

        Assert.Equal(StorageOutcome.UnknownFolder, result.Outcome);
    }

    [Fact]
    public async Task FolderCannotMoveIntoItsOwnSubfolder()
    {
        var owner = await data.OwnerAsync();
        var parent = await data.FolderAsync(owner, "Parent");
        var child = await data.FolderAsync(owner, "Child", parent.ItemId);

        var result = await Commands.MoveAsync(owner, StorageAction.MoveFolder, Guid.NewGuid(), parent.ItemId,
            new StorageItemMove(parent.Version, child.ItemId, 0, 0), Token);

        Assert.Equal(StorageOutcome.MoveIntoItself, result.Outcome);
    }

    [Fact]
    public async Task MovedFileIsInItsNewFolder()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        var file = await data.FileAsync(owner);

        var moved = StorageTestData.Saved(await Commands.MoveAsync(owner, StorageAction.MoveFile, Guid.NewGuid(), file.ItemId,
            new StorageItemMove(file.Version, folder.ItemId, 0, 0), Token));

        var listed = Assert.Single((await data.TreeAsync(owner)).Files);
        Assert.Equal((folder.ItemId, moved.Version), (listed.ParentFolderId, listed.Version));
    }

    [Fact]
    public async Task FolderThatHoldsSomethingIsNotRemoved()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        await data.FileAsync(owner, parentFolderId: folder.ItemId);

        var result = await Commands.RemoveAsync(owner, StorageAction.RemoveFolder, Guid.NewGuid(), folder.ItemId, folder.Version, Token);

        Assert.Equal(StorageOutcome.FolderNotEmpty, result.Outcome);
    }

    [Fact]
    public async Task RemovedFileLeavesTheTree()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);

        await Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);

        Assert.Empty((await data.TreeAsync(owner)).Files);
    }

    [Fact]
    public async Task EditedFileHasItsNewTitleAndBody()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);

        await Commands.EditFileAsync(owner, Guid.NewGuid(), file.ItemId, new StorageItemEdit(file.Version, "Orders", "Hold."), Token);

        var read = (await data.Storages.GetFileAsync(owner, file.ItemId, Token)).Value!;
        Assert.Equal(("Orders", "Hold."), (read.File.Title, read.Body));
    }

    [Fact]
    public async Task EditOfAFileChangedSinceItWasReadIsRefused()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);
        await Commands.EditFileAsync(owner, Guid.NewGuid(), file.ItemId, new StorageItemEdit(file.Version, "Orders", "Hold."), Token);

        var result = await Commands.EditFileAsync(owner, Guid.NewGuid(), file.ItemId,
            new StorageItemEdit(file.Version, "Other", "Go."), Token);

        Assert.Equal(StorageOutcome.ChangedSinceRead, result.Outcome);
    }

    [Fact]
    public async Task RenameOfAFolderRemovedOnAnotherDeviceIsRefused()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        await Commands.RemoveAsync(owner, StorageAction.RemoveFolder, Guid.NewGuid(), folder.ItemId, folder.Version, Token);

        var result = await Commands.RenameFolderAsync(owner, Guid.NewGuid(), folder.ItemId,
            new StorageItemEdit(folder.Version, "Plans"), Token);

        Assert.Equal(StorageOutcome.ChangedSinceRead, result.Outcome);
    }

    [Fact]
    public async Task EditOfAFileRemovedOnAnotherDeviceIsRefused()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);
        await Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);

        var result = await Commands.EditFileAsync(owner, Guid.NewGuid(), file.ItemId,
            new StorageItemEdit(file.Version, "Other", "Go."), Token);

        Assert.Equal(StorageOutcome.ChangedSinceRead, result.Outcome);
    }

    [Fact]
    public async Task ChangeToAnotherItemIsNotRefusedByAChangeOnAnotherDevice()
    {
        var owner = await data.OwnerAsync();
        var first = await data.FileAsync(owner, "One");
        var second = await data.FileAsync(owner, "Two");
        await Commands.EditFileAsync(owner, Guid.NewGuid(), first.ItemId, new StorageItemEdit(first.Version, "One", "Changed."), Token);

        var result = await Commands.EditFileAsync(owner, Guid.NewGuid(), second.ItemId,
            new StorageItemEdit(second.Version, "Two", "Changed."), Token);

        Assert.Equal(StorageOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task RepeatedAddMakesOneFile()
    {
        var owner = await data.OwnerAsync();
        var requestId = Guid.NewGuid();
        var file = new NewStorageItem(null, "Memo", "Run.");

        var first = await Commands.AddFileAsync(owner, requestId, file, Token);
        var again = await Commands.AddFileAsync(owner, requestId, file, Token);

        Assert.Equal((first.Value, 1), (again.Value, (await data.TreeAsync(owner)).Files.Count));
    }

    [Fact]
    public async Task RepeatedEditAnswersItsFirstResult()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);
        var requestId = Guid.NewGuid();
        var edit = new StorageItemEdit(file.Version, "Orders", "Hold.");

        var first = await Commands.EditFileAsync(owner, requestId, file.ItemId, edit, Token);
        var again = await Commands.EditFileAsync(owner, requestId, file.ItemId, edit, Token);

        Assert.Equal(first.Value, again.Value);
    }

    [Fact]
    public async Task RepeatedMoveAnswersItsFirstResult()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        var file = await data.FileAsync(owner);
        var requestId = Guid.NewGuid();

        var move = new StorageItemMove(file.Version, folder.ItemId, 0, 0);

        var first = await Commands.MoveAsync(owner, StorageAction.MoveFile, requestId, file.ItemId, move, Token);
        var again = await Commands.MoveAsync(owner, StorageAction.MoveFile, requestId, file.ItemId, move, Token);

        Assert.Equal(first.Value, again.Value);
    }

    [Fact]
    public async Task RepeatedRemovalAnswersItsFirstResult()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);
        var requestId = Guid.NewGuid();

        var first = await Commands.RemoveAsync(owner, StorageAction.RemoveFile, requestId, file.ItemId, file.Version, Token);
        var again = await Commands.RemoveAsync(owner, StorageAction.RemoveFile, requestId, file.ItemId, file.Version, Token);

        Assert.Equal((StorageOutcome.Succeeded, first.Value), (again.Outcome, again.Value));
    }

    [Fact]
    public async Task SameRequestIdWithOtherContentIsRefused()
    {
        var owner = await data.OwnerAsync();
        var requestId = Guid.NewGuid();
        await Commands.AddFolderAsync(owner, requestId, new NewStorageItem(null, "Notes"), Token);

        var result = await Commands.AddFolderAsync(owner, requestId, new NewStorageItem(null, "Other"), Token);

        Assert.Equal(StorageOutcome.RequestIdInUse, result.Outcome);
    }

    [Fact]
    public async Task ClosedRequestGivesItsFirstResult()
    {
        var owner = await data.OwnerAsync();
        var requestId = Guid.NewGuid();
        var first = await Commands.AddFolderAsync(owner, requestId, new NewStorageItem(null, "Notes"), Token);

        var closed = await Commands.CloseRequestAsync(owner, StorageAction.AddFolder, requestId, Token);

        Assert.Equal(first.Value, closed.Value!.First);
    }

    [Fact]
    public async Task LateCopyOfAClosedRequestIsRefused()
    {
        var owner = await data.OwnerAsync();
        var requestId = Guid.NewGuid();
        await Commands.CloseRequestAsync(owner, StorageAction.AddFolder, requestId, Token);

        var result = await Commands.AddFolderAsync(owner, requestId, new NewStorageItem(null, "Notes"), Token);

        Assert.Equal((StorageOutcome.RequestCancelled, 0), (result.Outcome, (await data.TreeAsync(owner)).Folders.Count));
    }

    [Fact]
    public async Task StorageHoldsAtMostTheTreeLimit()
    {
        var owner = await data.OwnerAsync();
        for (var index = 0; index < ContentTree.MaximumNodes; index++)
        {
            await data.FolderAsync(owner, $"Folder {index}");
        }

        var result = await Commands.AddFileAsync(owner, Guid.NewGuid(), new NewStorageItem(null, "Memo", "Run."), Token);

        Assert.Equal(StorageOutcome.StorageFull, result.Outcome);
    }

    [Fact]
    public async Task PlayerCannotAddAPicture()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();

        var result = await Commands.AddFileAsync(owner, Guid.NewGuid(),
            new NewStorageItem(null, "Memo", NewsTestData.Embed(picture)), Token);

        Assert.Equal(StorageOutcome.MediaNotAllowed, result.Outcome);
    }

    [Fact]
    public async Task PlayerCannotAddAPictureToACopy()
    {
        var owner = await data.OwnerAsync();
        var kept = await data.UploadPictureAsync("Kept");
        var other = await data.UploadPictureAsync("Other");
        var copy = await data.CopiedAsync(owner, body: NewsTestData.Embed(kept));

        var result = await Commands.EditFileAsync(owner, Guid.NewGuid(), copy.ItemId,
            new StorageItemEdit(copy.Version, "Supply run", $"{NewsTestData.Embed(kept)}\n\n{NewsTestData.Embed(other)}"), Token);

        Assert.Equal(StorageOutcome.MediaNotAllowed, result.Outcome);
    }

    [Fact]
    public async Task EditCanKeepOrDropTheCopysPicture()
    {
        var owner = await data.OwnerAsync();
        var kept = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: NewsTestData.Embed(kept));

        var result = await Commands.EditFileAsync(owner, Guid.NewGuid(), copy.ItemId,
            new StorageItemEdit(copy.Version, "Supply run", $"Notes.\n\n{NewsTestData.Embed(kept)}"), Token);

        Assert.Equal(StorageOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task PictureDroppedFromTheLastFileCanBeRemoved()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: NewsTestData.Embed(picture));
        await Commands.EditFileAsync(owner, Guid.NewGuid(), copy.ItemId, new StorageItemEdit(copy.Version, "Supply run", "Notes."), Token);

        Assert.Equal(MediaOutcome.Succeeded, await data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task ThirtyCharactersFirstItemsAtOnceAreAllSaved()
    {
        var owners = await data.OwnersAsync(30);

        var results = await Task.WhenAll(owners.Select(owner =>
            Commands.AddFileAsync(owner, Guid.NewGuid(), new NewStorageItem(null, "Memo", "Run."), Token)));

        Assert.All(results, result => Assert.Equal(StorageOutcome.Succeeded, result.Outcome));
    }

    [Fact]
    public async Task ItemsAddedAtOnceToOneStorageAreAllSaved()
    {
        var owner = await data.OwnerAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(index =>
            Commands.AddFolderAsync(owner, Guid.NewGuid(), new NewStorageItem(null, $"Folder {index}"), Token)));

        Assert.All(results, result => Assert.Equal(StorageOutcome.Succeeded, result.Outcome));
    }
}
