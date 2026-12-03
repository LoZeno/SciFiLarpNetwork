using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Which events each datapad command records on its stream, and that refused commands record none.</summary>
[Collection("Backend database integration")]
public sealed class DatapadEventTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadTestData data = new(factory);

    private static CancellationToken Token => DatapadTestData.Token;

    private IDatapadTreeService Tree => data.Tree;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task DatapadChangesAreRecordedAsEvents()
    {
        var datapad = await data.DatapadAsync();
        datapad = (await data.Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version,
            DatapadTestData.Definition("Second"), Token)).Value!;
        var (withFolder, folderId) = await data.FolderAsync(datapad);
        await Tree.EditFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(withFolder, folderId).Version,
            new DatapadFolderDefinition(null, "Logs", 1), Token);
        var (withFile, fileId) = await data.FileAsync(datapad, DatapadTestData.File());
        withFile = (await Tree.EditFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(withFile, fileId).Version,
            DatapadTestData.File(folderId), Token)).Value!;
        withFile = (await Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(withFile, fileId).Version, Token)).Value!;
        await Tree.RemoveFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(withFile, folderId).Version, Token);
        await data.Datapads.ArchiveDatapadAsync(datapad.DatapadId, Token);
        await data.Datapads.UnarchiveDatapadAsync(datapad.DatapadId, Token);

        Assert.Equal(
            [
                typeof(DatapadCreated), typeof(DatapadDetailsChanged), typeof(DatapadFolderAdded), typeof(DatapadFolderEdited),
                typeof(DatapadFileAdded), typeof(DatapadFileEdited), typeof(DatapadFileRemoved), typeof(DatapadFolderRemoved),
                typeof(DatapadArchived), typeof(DatapadUnarchived)
            ],
            await EventTypesAsync(datapad.DatapadId));
    }

    [Fact]
    public async Task EditWithTheSameValuesRecordsNoEvent()
    {
        var datapad = await data.DatapadAsync();
        var (withFile, fileId) = await data.FileAsync(datapad, DatapadTestData.File());

        await Tree.EditFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(withFile, fileId).Version, DatapadTestData.File(), Token);

        Assert.Equal([typeof(DatapadCreated), typeof(DatapadFileAdded)], await EventTypesAsync(datapad.DatapadId));
    }

    [Fact]
    public async Task RefusedMoveRecordsNoEvent()
    {
        var datapad = await data.DatapadAsync();
        var (withFolder, folderId) = await data.FolderAsync(datapad);

        await Tree.EditFolderAsync(datapad.DatapadId, folderId, DatapadTestData.FolderOf(withFolder, folderId).Version,
            new DatapadFolderDefinition(folderId, "Reports", 0), Token);

        Assert.Equal([typeof(DatapadCreated), typeof(DatapadFolderAdded)], await EventTypesAsync(datapad.DatapadId));
    }

    [Fact]
    public async Task FileEventRecordsTheMediaItUses()
    {
        var datapad = await data.DatapadAsync();
        var picture = await data.UploadPictureAsync();
        await data.FileAsync(datapad, DatapadTestData.File(body: News.NewsTestData.Embed(picture)));

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var added = (DatapadFileAdded)(await query.Events.FetchStreamAsync(datapad.DatapadId, token: Token))[1].Data;

        Assert.Equal([picture.MediaId], added.MediaIds);
    }

    private async Task<Type[]> EventTypesAsync(Guid datapadId)
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return [.. (await query.Events.FetchStreamAsync(datapadId, token: Token)).Select(item => item.Data.GetType())];
    }
}
