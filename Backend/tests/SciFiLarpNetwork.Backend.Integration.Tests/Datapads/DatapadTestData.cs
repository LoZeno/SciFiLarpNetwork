using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Creates datapads, their folders and files, and media through the public services.</summary>
internal sealed class DatapadTestData(AdministratorAuthenticationFactory factory)
{
    public IDatapadService Datapads => factory.Services.GetRequiredService<IDatapadService>();

    public IDatapadTreeService Tree => factory.Services.GetRequiredService<IDatapadTreeService>();

    public IDatapadCopyService Copies => factory.Services.GetRequiredService<IDatapadCopyService>();

    public IDatapadPrintService Prints => factory.Services.GetRequiredService<IDatapadPrintService>();

    public IMediaLibraryService Media => factory.Services.GetRequiredService<IMediaLibraryService>();

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task<DatapadDocument> StoredAsync(Guid datapadId)
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return (await session.LoadAsync<DatapadDocument>(datapadId, Token))!;
    }

    public static DatapadDefinition Definition(string name = "Captain's log", string? accessCode = "ABC123") =>
        new(name, "A battered datapad.", accessCode, 2);

    public async Task<DatapadDetails> DatapadAsync(string name = "Captain's log", string? accessCode = "ABC123") =>
        (await Datapads.CreateDatapadAsync(Guid.NewGuid(), Definition(name, accessCode), Token)).Value!;

    public async Task<DatapadDetails> ArchivedAsync(DatapadDetails datapad) =>
        (await Datapads.ArchiveDatapadAsync(datapad.DatapadId, Token)).Value!;

    public async Task<(DatapadDetails Datapad, Guid FolderId)> FolderAsync(DatapadDetails datapad, string name = "Reports",
        Guid? parentFolderId = null, int encryptionLevel = 0)
    {
        var folderId = Guid.NewGuid();
        var result = await Tree.AddFolderAsync(datapad.DatapadId, folderId,
            new DatapadFolderDefinition(parentFolderId, name, encryptionLevel), Token);
        return (result.Value!, folderId);
    }

    public static DatapadFileDefinition File(Guid? parentFolderId = null, string title = "Memo", string body = "# Memo\n\nRun.",
        int encryptionLevel = 0) =>
        new(parentFolderId, title, body, encryptionLevel);

    public async Task<(DatapadDetails Datapad, Guid FileId)> FileAsync(DatapadDetails datapad, DatapadFileDefinition definition)
    {
        var fileId = Guid.NewGuid();
        var result = await Tree.AddFileAsync(datapad.DatapadId, fileId, definition, Token);
        return (result.Value!, fileId);
    }

    public async Task<MediaSummary> UploadPictureAsync(string name = "Reactor schematic")
    {
        using var stream = new MemoryStream(NewsTestData.Picture());
        return (await Media.UploadMediaAsync(name, MediaOrigin.Datapads, stream, Token)).Value!;
    }

    public async Task<MediaSummary> UploadVideoAsync(string name = "Launch")
    {
        using var stream = new MemoryStream(NewsTestData.Video());
        return (await Media.UploadMediaAsync(name, MediaOrigin.Datapads, stream, Token)).Value!;
    }

    public static DatapadFolderSummary FolderOf(DatapadDetails datapad, Guid folderId) =>
        datapad.Folders.Single(folder => folder.FolderId == folderId);

    public static DatapadFileSummary FileOf(DatapadDetails datapad, Guid fileId) =>
        datapad.Files.Single(file => file.FileId == fileId);
}
