using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

[Collection("Backend database integration")]
public sealed class DatapadTreeServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadTestData data = new(factory);

    private static CancellationToken Token => DatapadTestData.Token;

    private IDatapadTreeService Tree => data.Tree;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AddedFolderHasItsTrimmedNameLevelAndVersion()
    {
        var datapad = await data.DatapadAsync();
        var folderId = Guid.NewGuid();

        var result = await Tree.AddFolderAsync(datapad.DatapadId, folderId, new DatapadFolderDefinition(null, "  Reports ", 3), Token);

        var folder = DatapadTestData.FolderOf(result.Value!, folderId);
        Assert.Equal(new DatapadFolderSummary(folderId, null, "Reports", 3, 2, true, folder.CreatedAtUtc, 2), folder);
    }

    [Fact]
    public async Task AddedFileIsListedWithoutItsBodyAndReadWithIt()
    {
        var datapad = await data.DatapadAsync();
        var (_, folderId) = await data.FolderAsync(datapad);
        var (_, fileId) = await data.FileAsync(datapad, DatapadTestData.File(folderId, "  Memo  ", "Run *now*.", 1));

        var file = await Tree.GetFileAsync(datapad.DatapadId, fileId, Token);

        Assert.Equal(("Memo", folderId, "Run *now*.", 1), (file!.File.Title, file.File.ParentFolderId, file.Body, file.File.EncryptionLevel));
    }

    [Fact]
    public async Task UnknownFileIsNull()
    {
        var datapad = await data.DatapadAsync();

        Assert.Null(await Tree.GetFileAsync(datapad.DatapadId, Guid.NewGuid(), Token));
    }

    [Fact]
    public async Task FolderInAnUnknownDatapadIsNotFound()
    {
        var result = await Tree.AddFolderAsync(Guid.NewGuid(), Guid.NewGuid(), new DatapadFolderDefinition(null, "Reports", 0), Token);

        Assert.Equal(DatapadOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task EmptyFolderIdentifierIsRefused()
    {
        var datapad = await data.DatapadAsync();

        var result = await Tree.AddFolderAsync(datapad.DatapadId, Guid.Empty, new DatapadFolderDefinition(null, "Reports", 0), Token);

        Assert.Equal(DatapadOutcome.InvalidId, result.Outcome);
    }

    [Fact]
    public async Task InvalidFileIsRefusedAndNothingIsSaved()
    {
        var datapad = await data.DatapadAsync();

        await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(body: " "), Token);

        Assert.Empty((await data.Datapads.GetDatapadAsync(datapad.DatapadId, Token))!.Files);
    }

    [Fact]
    public async Task RepeatedFolderAdditionChangesNothing()
    {
        var datapad = await data.DatapadAsync();
        var folderId = Guid.NewGuid();
        var definition = new DatapadFolderDefinition(null, "Reports", 0);
        var first = await Tree.AddFolderAsync(datapad.DatapadId, folderId, definition, Token);

        var repeated = await Tree.AddFolderAsync(datapad.DatapadId, folderId, definition, Token);

        Assert.Equivalent(first.Value, repeated.Value, strict: true);
    }

    [Fact]
    public async Task RepeatedFileAdditionChangesNothing()
    {
        var datapad = await data.DatapadAsync();
        var fileId = Guid.NewGuid();
        var first = await Tree.AddFileAsync(datapad.DatapadId, fileId, DatapadTestData.File(), Token);

        var repeated = await Tree.AddFileAsync(datapad.DatapadId, fileId, DatapadTestData.File(), Token);

        Assert.Equivalent(first.Value, repeated.Value, strict: true);
    }

    [Fact]
    public async Task SameFolderIdentifierWithOtherValuesIsRefused()
    {
        var datapad = await data.DatapadAsync();
        var folderId = Guid.NewGuid();
        await Tree.AddFolderAsync(datapad.DatapadId, folderId, new DatapadFolderDefinition(null, "Reports", 0), Token);

        var result = await Tree.AddFolderAsync(datapad.DatapadId, folderId, new DatapadFolderDefinition(null, "Logs", 0), Token);

        Assert.Equal(DatapadOutcome.IdInUse, result.Outcome);
    }

    [Fact]
    public async Task FileIdentifierUsedByAFolderIsRefused()
    {
        var datapad = await data.DatapadAsync();
        var (_, folderId) = await data.FolderAsync(datapad);

        var result = await Tree.AddFileAsync(datapad.DatapadId, folderId, DatapadTestData.File(), Token);

        Assert.Equal(DatapadOutcome.IdInUse, result.Outcome);
    }

    [Fact]
    public async Task IdentifierOfARemovedFileCannotBeReused()
    {
        var datapad = await data.DatapadAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File());
        await Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(added, fileId).Version, Token);

        var result = await Tree.AddFileAsync(datapad.DatapadId, fileId, DatapadTestData.File(), Token);

        Assert.Equal(DatapadOutcome.IdInUse, result.Outcome);
    }

    [Fact]
    public async Task SameNodeIdentifierMayBeUsedInAnotherDatapad()
    {
        var first = await data.DatapadAsync("First", "AAA111");
        var second = await data.DatapadAsync("Second", "BBB222");
        var (_, folderId) = await data.FolderAsync(first);

        var result = await Tree.AddFolderAsync(second.DatapadId, folderId, new DatapadFolderDefinition(null, "Reports", 0), Token);

        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentCopiesOfAFileAdditionBothReturnTheTree()
    {
        var datapad = await data.DatapadAsync();
        var fileId = Guid.NewGuid();

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var results = await Task.WhenAll(
            Tree.AddFileAsync(datapad.DatapadId, fileId, DatapadTestData.File(), Token),
            Tree.AddFileAsync(datapad.DatapadId, fileId, DatapadTestData.File(), Token));

        Assert.Equal([(DatapadOutcome.Succeeded, 1), (DatapadOutcome.Succeeded, 1)],
            results.Select(result => (result.Outcome, result.Value?.Files.Count ?? 0)));
    }

    [Fact]
    public async Task ConcurrentAdditionsOfTheSameNameLeaveOne()
    {
        var datapad = await data.DatapadAsync();

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var results = await Task.WhenAll(
            Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(), Token),
            Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(), Token));

        Assert.Equal([DatapadOutcome.Succeeded, DatapadOutcome.NameUsedInFolder], results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task ConcurrentEditsOfDifferentFilesBothSucceed()
    {
        var datapad = await data.DatapadAsync();
        var (_, firstId) = await data.FileAsync(datapad, DatapadTestData.File(title: "First"));
        var (added, secondId) = await data.FileAsync(datapad, DatapadTestData.File(title: "Second"));

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var results = await Task.WhenAll(
            Tree.EditFileAsync(datapad.DatapadId, firstId, DatapadTestData.FileOf(added, firstId).Version,
                DatapadTestData.File(title: "First", body: "New first text."), Token),
            Tree.EditFileAsync(datapad.DatapadId, secondId, DatapadTestData.FileOf(added, secondId).Version,
                DatapadTestData.File(title: "Second", body: "New second text."), Token));

        Assert.Equal([DatapadOutcome.Succeeded, DatapadOutcome.Succeeded], results.Select(result => result.Outcome));
    }

    [Fact]
    public async Task ConcurrentEditsOfTheSameFileRefuseOne()
    {
        var datapad = await data.DatapadAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File());
        var version = DatapadTestData.FileOf(added, fileId).Version;

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var results = await Task.WhenAll(
            Tree.EditFileAsync(datapad.DatapadId, fileId, version, DatapadTestData.File(body: "One text."), Token),
            Tree.EditFileAsync(datapad.DatapadId, fileId, version, DatapadTestData.File(body: "Another text."), Token));

        Assert.Equal([DatapadOutcome.Succeeded, DatapadOutcome.ConcurrentChange], results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task UnknownParentFolderIsRefused()
    {
        var datapad = await data.DatapadAsync();

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(Guid.NewGuid()), Token);

        Assert.Equal(DatapadOutcome.UnknownFolder, result.Outcome);
    }

    [Fact]
    public async Task FolderOfAnotherDatapadIsAnUnknownFolder()
    {
        var other = await data.DatapadAsync("Other", "XYZ789");
        var (_, folderId) = await data.FolderAsync(other);
        var datapad = await data.DatapadAsync();

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(folderId), Token);

        Assert.Equal(DatapadOutcome.UnknownFolder, result.Outcome);
    }

    [Fact]
    public async Task SameNameInTheSameFolderIsRefusedIgnoringCase()
    {
        var datapad = await data.DatapadAsync();
        await data.FileAsync(datapad, DatapadTestData.File(title: "Memo"));

        var result = await Tree.AddFolderAsync(datapad.DatapadId, Guid.NewGuid(), new DatapadFolderDefinition(null, "MEMO", 0), Token);

        Assert.Equal(DatapadOutcome.NameUsedInFolder, result.Outcome);
    }

    [Fact]
    public async Task NameOfARemovedFileCanBeUsedAgain()
    {
        var datapad = await data.DatapadAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File(title: "Memo"));
        await Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(added, fileId).Version, Token);

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(title: "Memo"), Token);

        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EditMovesAFileToAnotherFolder()
    {
        var datapad = await data.DatapadAsync();
        var (_, folderId) = await data.FolderAsync(datapad);
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File());

        var result = await Tree.EditFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(added, fileId).Version,
            DatapadTestData.File(folderId), Token);

        Assert.Equal(folderId, DatapadTestData.FileOf(result.Value!, fileId).ParentFolderId);
    }

    [Fact]
    public async Task EditCannotMoveAFolderIntoItsSubfolder()
    {
        var datapad = await data.DatapadAsync();
        var (_, outerId) = await data.FolderAsync(datapad, "Outer");
        var (withInner, innerId) = await data.FolderAsync(datapad, "Inner", outerId);

        var result = await Tree.EditFolderAsync(datapad.DatapadId, outerId, DatapadTestData.FolderOf(withInner, outerId).Version,
            new DatapadFolderDefinition(innerId, "Outer", 0), Token);

        Assert.Equal(DatapadOutcome.MoveIntoItself, result.Outcome);
    }

    [Fact]
    public async Task EditCannotMoveAFolderIntoItself()
    {
        var datapad = await data.DatapadAsync();
        var (withFolder, folderId) = await data.FolderAsync(datapad, "Reports");

        var result = await Tree.EditFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(withFolder, folderId).Version,
            new DatapadFolderDefinition(folderId, "Reports", 0), Token);

        Assert.Equal(DatapadOutcome.MoveIntoItself, result.Outcome);
    }

    [Fact]
    public async Task EditBasedOnAnOldFolderVersionIsRefused()
    {
        var datapad = await data.DatapadAsync();
        var (added, folderId) = await data.FolderAsync(datapad);
        var version = DatapadTestData.FolderOf(added, folderId).Version;
        await Tree.EditFolderAsync(datapad.DatapadId, folderId, version, new DatapadFolderDefinition(null, "Logs", 0), Token);

        var result = await Tree.EditFolderAsync(datapad.DatapadId, folderId, version, new DatapadFolderDefinition(null, "Notes", 0), Token);

        Assert.Equal(DatapadOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task ChangingOneFileDoesNotMakeAnEditOfAnotherStale()
    {
        var datapad = await data.DatapadAsync();
        var (_, firstId) = await data.FileAsync(datapad, DatapadTestData.File(title: "First"));
        var (both, secondId) = await data.FileAsync(datapad, DatapadTestData.File(title: "Second"));
        await Tree.EditFileAsync(datapad.DatapadId, firstId, DatapadTestData.FileOf(both, firstId).Version,
            DatapadTestData.File(title: "First", body: "Changed."), Token);

        var result = await Tree.EditFileAsync(datapad.DatapadId, secondId, DatapadTestData.FileOf(both, secondId).Version,
            DatapadTestData.File(title: "Second", body: "Changed too."), Token);

        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EditOfARemovedFileIsNotFound()
    {
        var datapad = await data.DatapadAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File());
        var version = DatapadTestData.FileOf(added, fileId).Version;
        await Tree.RemoveFileAsync(datapad.DatapadId, fileId, version, Token);

        var result = await Tree.EditFileAsync(datapad.DatapadId, fileId, version, DatapadTestData.File(body: "Back."), Token);

        Assert.Equal(DatapadOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task FolderWithContentCannotBeRemoved()
    {
        var datapad = await data.DatapadAsync();
        var (_, folderId) = await data.FolderAsync(datapad);
        var (withFile, _) = await data.FileAsync(datapad, DatapadTestData.File(folderId));

        var result = await Tree.RemoveFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(withFile, folderId).Version, Token);

        Assert.Equal(DatapadOutcome.FolderNotEmpty, result.Outcome);
    }

    [Fact]
    public async Task EmptyFolderIsRemoved()
    {
        var datapad = await data.DatapadAsync();
        var (added, folderId) = await data.FolderAsync(datapad);

        var result = await Tree.RemoveFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(added, folderId).Version, Token);

        Assert.Empty(result.Value!.Folders);
    }

    [Fact]
    public async Task RemovalBasedOnAnOldVersionIsRefused()
    {
        var datapad = await data.DatapadAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File());
        var version = DatapadTestData.FileOf(added, fileId).Version;
        await Tree.EditFileAsync(datapad.DatapadId, fileId, version, DatapadTestData.File(body: "Changed."), Token);

        var result = await Tree.RemoveFileAsync(datapad.DatapadId, fileId, version, Token);

        Assert.Equal(DatapadOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task ArchivedDatapadCanStillChangeItsFiles()
    {
        var datapad = await data.ArchivedAsync(await data.DatapadAsync());

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(), Token);

        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task TreeCannotHoldMoreThanTheMaximumItems()
    {
        var datapad = await data.DatapadAsync();
        for (var index = 0; index < ContentTree.MaximumNodes; index++)
        {
            await Tree.AddFolderAsync(datapad.DatapadId, Guid.NewGuid(), new DatapadFolderDefinition(null, $"Folder {index}", 0), Token);
        }

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(), Token);

        Assert.Equal(DatapadOutcome.TooManyItems, result.Outcome);
    }

    [Fact]
    public async Task GatesFollowTheDatapadsHackingDifficulty()
    {
        var datapad = await data.DatapadAsync();
        var (_, openId) = await data.FolderAsync(datapad, "Open", encryptionLevel: 1);
        var (_, lockedId) = await data.FolderAsync(datapad, "Locked", openId, 5);
        var (tree, fileId) = await data.FileAsync(datapad, DatapadTestData.File(lockedId, encryptionLevel: 2));

        Assert.Equal(
            [(openId, 2, false), (lockedId, 2, true), (fileId, 5, false)],
            [
                .. tree.Folders.Select(folder => (folder.FolderId, folder.InheritedLevel, folder.IsGate)),
                .. tree.Files.Select(file => (file.FileId, file.InheritedLevel, file.IsGate))
            ]);
    }

    [Fact]
    public async Task FileListsTheMediaItsBodyUsesOnceInOrder()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();
        var video = await data.UploadVideoAsync();
        var body = $"{NewsTestData.Embed(video)}\n\n{NewsTestData.Embed(picture)}\n\n{NewsTestData.Embed(video)}";
        var (_, fileId) = await data.FileAsync(datapad, DatapadTestData.File(body: body));

        var file = await Tree.GetFileAsync(datapad.DatapadId, fileId, Token);

        Assert.Equal([video.MediaId, picture.MediaId], file!.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task MediaNotInTheLibraryIsRefused()
    {
        var datapad = await data.DatapadAsync();

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(),
            DatapadTestData.File(body: $"![Schematic](media:{Guid.NewGuid():D})"), Token);

        Assert.Equal(DatapadOutcome.UnknownMedia, result.Outcome);
    }

    [Fact]
    public async Task ExternalPictureIsRefused()
    {
        var datapad = await data.DatapadAsync();

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(),
            DatapadTestData.File(body: "![Schematic](https://example.com/a.png)"), Token);

        Assert.Equal(DatapadOutcome.ExternalImage, result.Outcome);
    }

    [Fact]
    public async Task VideoOptionsOnAPictureAreRefused()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(),
            DatapadTestData.File(body: NewsTestData.Embed(picture, "autoplay")), Token);

        Assert.Equal(DatapadOutcome.OptionsOnPicture, result.Outcome);
    }

    [Fact]
    public async Task MoreThanTheMaximumMediaIsRefused()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();
        var body = string.Join("\n\n", Enumerable.Repeat(NewsTestData.Embed(picture), 11));

        var result = await Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(body: body), Token);

        Assert.Equal(DatapadOutcome.TooManyMedia, result.Outcome);
    }

    [Fact]
    public async Task RemovedFileKeepsNeitherItsTextNorItsMedia()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File(body: NewsTestData.Embed(picture)));
        await Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(added, fileId).Version, Token);

        var stored = (await data.StoredAsync(datapad.DatapadId)).Files.Single(file => file.Id == fileId);

        Assert.Equal((string.Empty, 0), (stored.Body, stored.MediaIds.Length));
    }

    [Fact]
    public async Task MediaADatapadFileUsesCannotBeRemoved()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();
        await data.FileAsync(datapad, DatapadTestData.File(body: NewsTestData.Embed(picture)));

        Assert.Equal(MediaOutcome.InUse, await data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task MediaCanBeRemovedOnceNoFileUsesItAnyMore()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();
        var (added, fileId) = await data.FileAsync(datapad, DatapadTestData.File(body: NewsTestData.Embed(picture)));
        await Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(added, fileId).Version, Token);

        Assert.Equal(MediaOutcome.Succeeded, await data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task ConcurrentRemovalAndFirstUseNeverLeaveAFileShowingRemovedMedia()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var add = Tree.AddFileAsync(datapad.DatapadId, Guid.NewGuid(), DatapadTestData.File(body: NewsTestData.Embed(picture)), Token);
        var remove = data.Media.RemoveMediaAsync(picture.MediaId, Token);
        await Task.WhenAll(add, remove);

        Assert.Contains(
            ((await add).Outcome, await remove),
            new[] { (DatapadOutcome.Succeeded, MediaOutcome.ConcurrentChange), (DatapadOutcome.UnknownMedia, MediaOutcome.Succeeded) });
    }
}
