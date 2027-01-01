using System.Text.Json;
using Marten;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>What a Storage and its request ids leave in current data (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageRecordsTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RemovedFileLeavesOnlyItsId()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: $"Secret plans. {News.NewsTestData.Embed(picture)}");
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), copy.ItemId, copy.Version, Token);

        var stored = (await data.StoredAsync(owner))!;

        Assert.Equal((0, copy.ItemId), (stored.Files.Length, Assert.Single(stored.RemovedFileIds)));
    }

    [Fact]
    public async Task RemovedFolderLeavesOnlyItsId()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFolder, Guid.NewGuid(), folder.ItemId, folder.Version, Token);

        var stored = (await data.StoredAsync(owner))!;

        Assert.Equal((0, folder.ItemId), (stored.Folders.Length, Assert.Single(stored.RemovedFolderIds)));
    }

    /// <summary>Adding and removing files without end leaves a record of bounded size.</summary>
    [Fact]
    public async Task OnlyTheLatestRemovedIdsAreKept()
    {
        var owner = await data.OwnerAsync();
        var first = await data.FileAsync(owner);
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), first.ItemId, first.Version, Token);

        var later = await AppendRemovedFilesAsync(owner, StorageRules.RemovedIdsKept);

        Assert.Equal(later, (await data.StoredAsync(owner))!.RemovedFileIds);
    }

    [Fact]
    public async Task RemovedFileLeavesNoLevelChanges()
    {
        var owner = await data.OwnerAsync();
        await data.FolderAsync(owner);
        var before = (await data.StoredAsync(owner))!.LevelChanges;
        var file = await data.FileAsync(owner);
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);

        Assert.Equal(before, (await data.StoredAsync(owner))!.LevelChanges);
    }

    [Fact]
    public async Task SavedRequestsHoldNoTitleOrBody()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner, "Secret title", "Secret body");
        await data.Commands.EditFileAsync(owner, Guid.NewGuid(), file.ItemId,
            new StorageItemEdit(file.Version, "Secret title two", "Secret body two"), Token);
        await data.FolderAsync(owner, "Secret folder");

        await using var query = data.Store.QuerySession();
        var saved = await query.Query<ClientRequestDocument>().ToListAsync(Token);

        Assert.Equal((3, false), (saved.Count, saved.Any(request => JsonSerializer.Serialize(request).Contains("Secret", StringComparison.OrdinalIgnoreCase))));
    }

    /// <summary>Appends what adding and removing each file records, in one save instead of two requests a file.</summary>
    private async Task<Guid[]> AppendRemovedFilesAsync(StorageOwner owner, int count)
    {
        var streamId = StorageRules.StreamId(owner.CharacterId, owner.NetworkId);
        Guid[] files = [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];
        await using var session = data.Store.LightweightSession();
        session.Events.Append(streamId, files.SelectMany(fileId => new object[]
        {
            new StorageFileAdded(streamId, fileId, null, "Memo", "MEMO", "Run.", [], null, DateTimeOffset.UtcNow),
            new StorageFileRemoved(streamId, fileId, DateTimeOffset.UtcNow)
        }));
        await session.SaveChangesAsync(Token);
        return files;
    }
}
