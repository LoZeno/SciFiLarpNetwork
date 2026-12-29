using System.Net;
using Marten;
using Marten.Events.Daemon.Coordination;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Bringing deleted folders and files of a datapad back (SPEC-66).</summary>
[Collection("Datapads database")]
public sealed class DatapadRestoreServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadTestData _data = new(factory);

    private static CancellationToken Token => DatapadTestData.Token;

    private IDocumentStore Store => factory.Services.GetRequiredService<IDocumentStore>();

    private IDatapadRestoreService Restores => factory.Services.GetRequiredService<IDatapadRestoreService>();

    private IDatapadDeletionService Deletions => factory.Services.GetRequiredService<IDatapadDeletionService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RestoredFileHasItsLastTitleTextLevelAndFolder()
    {
        var (datapad, folderId) = await _data.FolderAsync(await _data.DatapadAsync());
        (datapad, var fileId) = await _data.FileAsync(datapad, DatapadTestData.File(folderId, body: "First."));
        datapad = (await _data.Tree.EditFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(datapad, fileId).Version,
            DatapadTestData.File(folderId, "Plan", "Last *words*.", 3), Token)).Value!;
        datapad = await RemoveFileAsync(datapad, fileId);

        await RestoreAsync(datapad, fileId);

        var file = (await _data.Tree.GetFileAsync(datapad.DatapadId, fileId, Token))!;
        Assert.Equal(("Plan", "Last *words*.", 3, folderId),
            (file.File.Title, file.Body, file.File.EncryptionLevel, file.File.ParentFolderId));
    }

    [Fact]
    public async Task FileRestoredTwiceStillHasItsText()
    {
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(), DatapadTestData.File(body: "Run."));
        datapad = (await RestoreAsync(await RemoveFileAsync(datapad, fileId), fileId)).Value!;

        await RestoreAsync(await RemoveFileAsync(datapad, fileId), fileId);

        Assert.Equal("Run.", (await _data.Tree.GetFileAsync(datapad.DatapadId, fileId, Token))!.Body);
    }

    [Fact]
    public async Task RestoredFolderReturnsToItsFolder()
    {
        var (datapad, outerId) = await _data.FolderAsync(await _data.DatapadAsync(), "Outer");
        (datapad, var innerId) = await _data.FolderAsync(datapad, "Inner", outerId, 2);
        datapad = await RemoveFolderAsync(datapad, innerId);

        var restored = await RestoreAsync(datapad, innerId);

        var folder = DatapadTestData.FolderOf(restored.Value!, innerId);
        Assert.Equal(("Inner", outerId, 2), (folder.Name, folder.ParentFolderId, folder.EncryptionLevel));
    }

    [Fact]
    public async Task FileOfADeletedFolderReturnsToTheTop()
    {
        var (datapad, fileId) = await FileOfADeletedFolderAsync(folderLevel: 0);

        var restored = await RestoreAsync(datapad, fileId);

        Assert.Null(DatapadTestData.FileOf(restored.Value!, fileId).ParentFolderId);
    }

    [Fact]
    public async Task UsedNameGetsTheFirstFreeNumber()
    {
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(), DatapadTestData.File());
        datapad = await RemoveFileAsync(datapad, fileId);
        await _data.FolderAsync(datapad, "MEMO");
        await _data.FolderAsync(datapad, "Memo (2)");

        var restored = await RestoreAsync(datapad, fileId);

        Assert.Equal("Memo (3)", DatapadTestData.FileOf(restored.Value!, fileId).Title);
    }

    [Fact]
    public async Task FullDatapadRefusesTheRestore()
    {
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(), DatapadTestData.File());
        datapad = await RemoveFileAsync(datapad, fileId);
        for (var index = 0; index < 200; index++)
        {
            await _data.FolderAsync(datapad, $"Folder {index}");
        }

        Assert.Equal(DatapadOutcome.TooManyItems, (await RestoreAsync(datapad, fileId)).Outcome);
    }

    [Fact]
    public async Task LowerLevelRestoresNothingUntilItIsConfirmed()
    {
        var (datapad, fileId) = await FileOfADeletedFolderAsync(folderLevel: 5);

        var refused = await RestoreAsync(datapad, fileId);

        Assert.Equal((DatapadOutcome.RestoreLowersLevel, 0), (refused.Outcome, (await CurrentAsync(datapad)).Files.Count));
    }

    [Fact]
    public async Task DeletedFileTellsItsOldAndNewLevel()
    {
        var (datapad, fileId) = await FileOfADeletedFolderAsync(folderLevel: 5);

        var file = await DeletedAsync(datapad, fileId);

        Assert.Equal((5, 2), (file.DeletedEffectiveLevel, file.RestoredEffectiveLevel));
    }

    [Fact]
    public async Task ConfirmedRestoreKeepsTheFilesOwnLevel()
    {
        var (datapad, fileId) = await FileOfADeletedFolderAsync(folderLevel: 5);

        var restored = await RestoreAsync(datapad, fileId, confirmedLevel: 2);

        Assert.Equal(0, DatapadTestData.FileOf(restored.Value!, fileId).EncryptionLevel);
    }

    [Fact]
    public async Task ConfirmationOfAnotherLevelIsRefused()
    {
        var (datapad, fileId) = await FileOfADeletedFolderAsync(folderLevel: 5);

        Assert.Equal(DatapadOutcome.RestoreLowersLevel, (await RestoreAsync(datapad, fileId, confirmedLevel: 3)).Outcome);
    }

    [Fact]
    public async Task FileThatIsNotDeletedIsNotRestored()
    {
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(), DatapadTestData.File());

        var result = await Restores.RestoreAsync(datapad.DatapadId, fileId, 2, null, Token);

        Assert.Equal(DatapadOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task StaleVersionIsNotRestored()
    {
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(), DatapadTestData.File());
        datapad = await RemoveFileAsync(datapad, fileId);

        var result = await Restores.RestoreAsync(datapad.DatapadId, fileId, 2, null, Token);

        Assert.Equal(DatapadOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task UnknownItemIsNotFound()
    {
        var datapad = await _data.DatapadAsync();

        var result = await Restores.RestoreAsync(datapad.DatapadId, Guid.NewGuid(), 1, null, Token);

        Assert.Equal(DatapadOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task DeletedItemsOfAnUnknownDatapadAreNull() =>
        Assert.Null(await Restores.GetDeletedItemsAsync(Guid.NewGuid(), Token));

    [Fact]
    public async Task RestoredFileUsesItsPictureAgain()
    {
        var picture = await _data.UploadPictureAsync();
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(),
            DatapadTestData.File(body: NewsTestData.Embed(picture)));

        await RestoreAsync(await RemoveFileAsync(datapad, fileId), fileId);

        Assert.Equal(MediaOutcome.InUse, await _data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task RestoredFileKeepsThePlaceOfAPictureThatIsGone()
    {
        var (datapad, fileId, picture) = await RestoredWithoutItsPictureAsync();

        var file = (await _data.Tree.GetFileAsync(datapad.DatapadId, fileId, Token))!;

        Assert.Equal((NewsTestData.Embed(picture), 0), (file.Body, file.Media.Count));
    }

    [Fact]
    public async Task NextEditMustTakeThePictureThatIsGoneOut()
    {
        var (datapad, fileId, picture) = await RestoredWithoutItsPictureAsync();

        var result = await _data.Tree.EditFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(datapad, fileId).Version,
            DatapadTestData.File(title: "Renamed", body: NewsTestData.Embed(picture)), Token);

        Assert.Equal(DatapadOutcome.UnknownMedia, result.Outcome);
    }

    [Fact]
    public async Task SavedCopyLeavesThePictureThatIsGoneOutAndKeepsItsText()
    {
        var reader = new DatapadReaderTestData(factory);
        var kira = await reader.Characters.SignedInAsync();
        var (_, fileId, picture) = await RestoredWithoutItsPictureAsync();

        using var saved = await reader.SaveAsync(kira, await reader.OpeningIdAsync(kira), fileId);
        var copy = await ReadAsync(await reader.Characters.SendAsync(kira, HttpMethod.Get, saved.Headers.Location!.OriginalString));

        Assert.Equal((HttpStatusCode.Created, picture.Name),
            (saved.StatusCode, copy.Property("body").GetString()));
    }

    [Fact]
    public async Task HackerMustHackARestoredFileAgain()
    {
        var hacking = new DatapadHackingTestData(factory);
        var datapad = await hacking.DatapadAsync(0, fileLevel: 1);
        var kira = await hacking.Challenges.HackerAsync();
        await hacking.OpenedAsync(kira);
        await hacking.HackAsync(kira, DatapadHackingTestData.FileTarget, datapad.FileId);
        var details = (await _data.Datapads.GetDatapadAsync(datapad.DatapadId, Token))!;

        await RestoreAsync(await RemoveFileAsync(details, datapad.FileId), datapad.FileId);

        Assert.Equal(HttpStatusCode.NotFound, await hacking.ReadFileAsync(kira, datapad));
    }

    [Fact]
    public async Task ConcurrentDeletesOfOneFileLeaveOneRemoval()
    {
        var (datapad, fileId) = await _data.FileAsync(await ReadWriteAsync(), DatapadTestData.File());
        var version = DatapadTestData.FileOf(datapad, fileId).Version;
        var (first, firstOpening) = await OpenedAsync();
        var (second, secondOpening) = await OpenedAsync();

        await factory.Clock.RaceAsync(
            () => Deletions.DeleteAsync(first, new DatapadDeletion(Guid.NewGuid(), firstOpening, false, fileId, version), Token),
            () => Deletions.DeleteAsync(second, new DatapadDeletion(Guid.NewGuid(), secondOpening, false, fileId, version), Token));

        Assert.Single(await EventsAsync(datapad), typeof(DatapadFileRemoved));
    }

    [Fact]
    public async Task ConcurrentDeletesOfOneFileRefuseTheLater()
    {
        var (datapad, fileId) = await _data.FileAsync(await ReadWriteAsync(), DatapadTestData.File());
        var version = DatapadTestData.FileOf(datapad, fileId).Version;
        var (first, firstOpening) = await OpenedAsync();
        var (second, secondOpening) = await OpenedAsync();

        var outcomes = await factory.Clock.RaceAsync(
            () => Deletions.DeleteAsync(first, new DatapadDeletion(Guid.NewGuid(), firstOpening, false, fileId, version), Token),
            () => Deletions.DeleteAsync(second, new DatapadDeletion(Guid.NewGuid(), secondOpening, false, fileId, version), Token));

        Assert.Equal([DatapadReaderOutcome.Succeeded, DatapadReaderOutcome.ChangedSinceRead], outcomes.Order());
    }

    [Fact]
    public async Task ConcurrentCopiesOfOneDeleteBothSucceed()
    {
        var (datapad, fileId) = await _data.FileAsync(await ReadWriteAsync(), DatapadTestData.File());
        var (reader, openingId) = await OpenedAsync();
        var deletion = new DatapadDeletion(Guid.NewGuid(), openingId, false, fileId, DatapadTestData.FileOf(datapad, fileId).Version);

        var outcomes = await factory.Clock.RaceAsync(
            () => Deletions.DeleteAsync(reader, deletion, Token), () => Deletions.DeleteAsync(reader, deletion, Token));

        Assert.Equal([DatapadReaderOutcome.Succeeded, DatapadReaderOutcome.Succeeded], outcomes);
    }

    [Fact]
    public async Task HackingLogTellsOfTheRemovalAndTheRestore()
    {
        var log = new HackingLogTestData(factory);
        var (datapad, folderId) = await _data.FolderAsync(await _data.DatapadAsync());
        await RestoreAsync(await RemoveFolderAsync(datapad, folderId), folderId);

        var entries = await log.EntriesAsync();

        Assert.Equal(
            [(HackingLogEntryKind.ItemRestored, HackingTarget.DatapadFolder, "Reports"), (HackingLogEntryKind.ItemDeleted, HackingTarget.DatapadFolder, "Reports")],
            entries.Select(entry => (entry.Kind, entry.Target, entry.TargetName)));
    }

    [Fact]
    public async Task HackingLogDoesNotHoldTheTextOfARestoredFile()
    {
        var (datapad, fileId) = await _data.FileAsync(await _data.DatapadAsync(), DatapadTestData.File(body: "Meet at dawn."));

        await RestoreAsync(await RemoveFileAsync(datapad, fileId), fileId);

        await new HackingLogTestData(factory).AssertHoldsNoneOfAsync("Meet at dawn", "ABC123");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ItemRemovedBeforeRemovalsWereToldIsListedAfterAStart(bool isFolder)
    {
        var (datapad, itemId) = await RemovedAsync(isFolder);
        var removed = await DeletedAsync(datapad, itemId);
        await ForgetRemovalsAsync();

        await StartAgainAsync();

        Assert.Equal(removed, await DeletedAsync(datapad, itemId));
    }

    [Fact]
    public async Task FileRemovedBeforeRemovalsWereToldIsRestoredWithItsTextAfterAStart()
    {
        var (datapad, fileId) = await RemovedAsync(isFolder: false);
        await ForgetRemovalsAsync();
        await StartAgainAsync();

        await RestoreAsync(datapad, fileId);

        Assert.Equal("Run.", (await _data.Tree.GetFileAsync(datapad.DatapadId, fileId, Token))!.Body);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HackingLogIsRebuiltWithoutRemovalsThatDoNotNameTheItem(bool isFolder)
    {
        var (datapad, itemId) = await RemovedAsync(isFolder);
        await ForgetRemovalNamesAsync();
        await RestoreAsync(datapad, itemId);

        await factory.Services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase()
            .RebuildProjectionAsync<HackingLogProjection>(Token);

        Assert.Equal([HackingLogEntryKind.ItemRestored],
            (await new HackingLogTestData(factory).EntriesAsync()).Select(entry => entry.Kind));
    }

    private async Task<(DatapadDetails Datapad, Guid ItemId)> RemovedAsync(bool isFolder)
    {
        var datapad = await _data.DatapadAsync();
        if (isFolder)
        {
            (datapad, var folderId) = await _data.FolderAsync(datapad);
            return (await RemoveFolderAsync(datapad, folderId), folderId);
        }

        (datapad, var fileId) = await _data.FileAsync(datapad, DatapadTestData.File(body: "Run."));
        return (await RemoveFileAsync(datapad, fileId), fileId);
    }

    private Task StartAgainAsync() => factory.Services.GetRequiredService<DatapadRemovalBackfill>().StartAsync(Token);

    /// <summary>Leaves the stored datapads as they were before SPEC-66.</summary>
    private Task ForgetRemovalsAsync()
    {
        var table = Store.Options.FindOrResolveDocumentType(typeof(DatapadDocument)).TableName.QualifiedName;
        return RunSqlAsync($"""
            update {table} set data = data || jsonb_build_object(
                'Folders', (select coalesce(jsonb_agg(folder - 'Removal'), '[]') from jsonb_array_elements(data -> 'Folders') folder),
                'Files', (select coalesce(jsonb_agg(file - 'Removal'), '[]') from jsonb_array_elements(data -> 'Files') file))
            """);
    }

    /// <summary>Leaves the stored removal events as they were before SPEC-66.</summary>
    private Task ForgetRemovalNamesAsync() =>
        RunSqlAsync($"""
            update {Store.Options.Events.DatabaseSchemaName}.mt_events set data = data - 'Name' - 'Title' - 'Player'
            where type in ('datapad_folder_removed', 'datapad_file_removed')
            """);

    private async Task RunSqlAsync(string sql)
    {
        await using var session = Store.LightweightSession();
        session.QueueSqlCommand(sql);
        await session.SaveChangesAsync(Token);
    }

    /// <summary>A file without a level of its own, deleted from a folder that was then deleted too.</summary>
    private async Task<(DatapadDetails Datapad, Guid FileId)> FileOfADeletedFolderAsync(int folderLevel)
    {
        var (datapad, folderId) = await _data.FolderAsync(await _data.DatapadAsync(), encryptionLevel: folderLevel);
        (datapad, var fileId) = await _data.FileAsync(datapad, DatapadTestData.File(folderId));
        return (await RemoveFolderAsync(await RemoveFileAsync(datapad, fileId), folderId), fileId);
    }

    private async Task<(DatapadDetails Datapad, Guid FileId, MediaSummary Picture)> RestoredWithoutItsPictureAsync()
    {
        var picture = await _data.UploadPictureAsync();
        var created = (await _data.Datapads.CreateDatapadAsync(Guid.NewGuid(),
            DatapadTestData.Definition() with { HackingDifficulty = 0 }, Token)).Value!;
        var (datapad, fileId) = await _data.FileAsync(created, DatapadTestData.File(body: NewsTestData.Embed(picture)));
        datapad = await RemoveFileAsync(datapad, fileId);
        Assert.Equal(MediaOutcome.Succeeded, await _data.Media.RemoveMediaAsync(picture.MediaId, Token));
        return ((await RestoreAsync(datapad, fileId)).Value!, fileId, picture);
    }

    private async Task<DatapadDetails> ReadWriteAsync() =>
        (await _data.Datapads.CreateDatapadAsync(Guid.NewGuid(),
            DatapadTestData.Definition() with { HackingDifficulty = 0, IsReadWrite = true }, Token)).Value!;

    private async Task<(DatapadReader Reader, Guid OpeningId)> OpenedAsync()
    {
        var reader = new DatapadReader(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var opened = await factory.Services.GetRequiredService<IDatapadReaderService>().OpenAsync(reader, "ABC123", Token);
        return (reader, opened.Value!.OpeningId);
    }

    private async Task<DatapadDetails> RemoveFileAsync(DatapadDetails datapad, Guid fileId) =>
        (await _data.Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(datapad, fileId).Version, Token)).Value!;

    private async Task<DatapadDetails> RemoveFolderAsync(DatapadDetails datapad, Guid folderId) =>
        (await _data.Tree.RemoveFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(datapad, folderId).Version,
            Token)).Value!;

    private async Task<DeletedDatapadItem> DeletedAsync(DatapadDetails datapad, Guid itemId) =>
        (await Restores.GetDeletedItemsAsync(datapad.DatapadId, Token))!.Items.Single(item => item.ItemId == itemId);

    private async Task<DatapadResult<DatapadDetails>> RestoreAsync(DatapadDetails datapad, Guid itemId, int? confirmedLevel = null) =>
        await Restores.RestoreAsync(datapad.DatapadId, itemId, (await DeletedAsync(datapad, itemId)).Version, confirmedLevel, Token);

    private async Task<DatapadDetails> CurrentAsync(DatapadDetails datapad) =>
        (await _data.Datapads.GetDatapadAsync(datapad.DatapadId, Token))!;

    private async Task<Type[]> EventsAsync(DatapadDetails datapad)
    {
        await using var query = Store.QuerySession();
        return [.. (await query.Events.FetchStreamAsync(datapad.DatapadId, token: Token)).Select(stored => stored.Data.GetType())];
    }
}
