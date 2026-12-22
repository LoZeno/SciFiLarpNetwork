using Marten;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary><b>Save to Storage</b>: copies to the top folder, with their pictures (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageCopyServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CopyIsAFileAtTheTop()
    {
        var owner = await data.OwnerAsync();

        var copy = await data.CopiedAsync(owner, "Supply run", "Meet at the dock.");

        var read = (await data.Storages.GetFileAsync(owner, copy.ItemId, Token)).Value!;
        Assert.Equal(("Supply run", null, "Meet at the dock."), (read.File.Title, read.File.ParentFolderId, read.Body));
    }

    [Fact]
    public async Task CopyOfAUsedTitleTakesTheFirstFreeSuffix()
    {
        var owner = await data.OwnerAsync();
        await data.CopiedAsync(owner);
        await data.CopiedAsync(owner);

        var third = await data.CopiedAsync(owner);

        var read = (await data.Storages.GetFileAsync(owner, third.ItemId, Token)).Value!;
        Assert.Equal("Supply run (3)", read.File.Title);
    }

    [Fact]
    public async Task SuffixedTitleStaysWithinTheNameLimit()
    {
        var owner = await data.OwnerAsync();
        var title = new string('a', 128);
        await data.CopiedAsync(owner, title);

        var second = await data.CopiedAsync(owner, title);

        var read = (await data.Storages.GetFileAsync(owner, second.ItemId, Token)).Value!;
        Assert.Equal(new string('a', 124) + " (2)", read.File.Title);
    }

    [Fact]
    public async Task RepeatedCopyMakesOneFile()
    {
        var owner = await data.OwnerAsync();
        var requestId = Guid.NewGuid();
        var copy = StorageTestData.Copy();

        await data.Copies.CopyAsync(owner, requestId, copy, Token);
        await data.Copies.CopyAsync(owner, requestId, copy, Token);

        Assert.Single((await data.TreeAsync(owner)).Files);
    }

    [Fact]
    public async Task CopyKeepsItsPicture()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();

        var result = await data.Copies.CopyAsync(owner, Guid.NewGuid(),
            StorageTestData.Copy(body: NewsTestData.Embed(picture)), Token);

        Assert.Equal(StorageOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task PictureShownByACopyCannotBeRemoved()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        await data.CopiedAsync(owner, body: NewsTestData.Embed(picture));

        Assert.Equal(MediaOutcome.InUse, await data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task PictureIsFreedWhenItsCopyIsRemoved()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: NewsTestData.Embed(picture));
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), copy.ItemId, copy.Version, Token);

        Assert.Equal(MediaOutcome.Succeeded, await data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task FirstUseIsRecordedAsPersonalFiles()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        await data.CopiedAsync(owner, body: NewsTestData.Embed(picture));

        await using var query = data.Store.QuerySession();
        var used = await query.Events.QueryRawEventDataOnly<MediaReferenced>().SingleAsync(Token);
        Assert.Equal(MediaUser.PersonalFiles, used.UsedBy);
    }

    [Fact]
    public async Task CopyShowingRemovedMediaIsRefused()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        await data.Media.RemoveMediaAsync(picture.MediaId, Token);

        var result = await data.Copies.CopyAsync(owner, Guid.NewGuid(),
            StorageTestData.Copy(body: NewsTestData.Embed(picture)), Token);

        Assert.Equal(StorageOutcome.UnknownMedia, result.Outcome);
    }

    [Fact]
    public async Task ThirtyCopiesOfOnePictureAtOnceAreAllSaved()
    {
        var owners = await data.OwnersAsync(30);
        var picture = await data.UploadPictureAsync();

        var results = await Task.WhenAll(owners.Select(owner =>
            data.Copies.CopyAsync(owner, Guid.NewGuid(), StorageTestData.Copy(body: NewsTestData.Embed(picture)), Token)));

        Assert.All(results, result => Assert.Equal(StorageOutcome.Succeeded, result.Outcome));
    }

    [Fact]
    public async Task CopiesOfOneTitleAtOnceTakeDifferentTitles()
    {
        var owner = await data.OwnerAsync();

        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => data.CopiedAsync(owner)));

        var titles = (await data.TreeAsync(owner)).Files.Select(file => file.Title).Order();
        Assert.Equal(["Supply run", "Supply run (2)", "Supply run (3)"], titles);
    }
}
