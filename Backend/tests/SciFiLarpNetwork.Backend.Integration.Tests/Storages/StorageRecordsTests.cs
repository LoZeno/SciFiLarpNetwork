using System.Text.Json;
using Marten;
using SciFiLarpNetwork.Backend.Application.Storages;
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
    public async Task RemovedFileKeepsNoBodyOrMedia()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: $"Secret plans. {News.NewsTestData.Embed(picture)}");
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), copy.ItemId, copy.Version, Token);

        var file = Assert.Single((await data.StoredAsync(owner))!.Files);

        Assert.Equal((true, "", 0), (file.IsRemoved, file.Body, file.MediaIds.Length));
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
}
