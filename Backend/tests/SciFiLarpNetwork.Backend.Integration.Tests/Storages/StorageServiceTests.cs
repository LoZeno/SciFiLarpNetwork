using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>Which Storage a character has on which network, and its identifier (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    private IStorageService Storages => data.Storages;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PlayerCharacterHasAnEmptyStorageOnTheDefaultNetwork()
    {
        var owner = await data.OwnerAsync();

        var storage = await data.TreeAsync(owner);

        Assert.Equal((0, 0), (storage.Folders.Count, storage.Files.Count));
    }

    [Fact]
    public async Task OpeningTheStorageTwiceKeepsItsIdentifier()
    {
        var owner = await data.OwnerAsync();
        var first = await data.TreeAsync(owner);

        Assert.Equal(first.StorageId, (await data.TreeAsync(owner)).StorageId);
    }

    [Fact]
    public async Task IdentifierIsStoredOnlyWhenTheStorageIsFirstUsed()
    {
        var owner = await data.OwnerAsync();

        Assert.Null(await data.StoredAsync(owner));
    }

    [Fact]
    public async Task EachNetworkHasItsOwnStorage()
    {
        var group = await data.Roster.CreateNetworkAsync("crew");
        var character = await data.Roster.CreateCharacterInAsync("Kira", group);
        var core = await data.Roster.CoreAsync();

        var onCore = await data.TreeAsync(StorageTestData.On(character, core));
        var onGroup = await data.TreeAsync(StorageTestData.On(character, group));

        Assert.NotEqual(onCore.StorageId, onGroup.StorageId);
    }

    [Fact]
    public async Task NetworkTheCharacterDoesNotHaveIsClosed()
    {
        var owner = await data.OwnerAsync();
        var other = await data.Roster.CreateNetworkAsync("crew");

        var result = await Storages.GetStorageAsync(owner with { NetworkId = other.NetworkId }, Token);

        Assert.Equal(StorageOutcome.Closed, result.Outcome);
    }

    [Fact]
    public async Task StorageIsClosedAfterTheNetworkIsLost()
    {
        var (character, group) = await CharacterWithGroupAsync();
        await data.FileAsync(StorageTestData.On(character, group));
        await SetGroupAsync(character, group, has: false);

        var result = await Storages.GetStorageAsync(StorageTestData.On(character, group), Token);

        Assert.Equal(StorageOutcome.Closed, result.Outcome);
    }

    [Fact]
    public async Task StorageComesBackUnchangedWhenTheNetworkIsRegained()
    {
        var (character, group) = await CharacterWithGroupAsync();
        var owner = StorageTestData.On(character, group);
        var file = await data.FileAsync(owner);
        var before = await data.TreeAsync(owner);
        await SetGroupAsync(character, group, has: false);
        await SetGroupAsync(character, group, has: true);

        var after = await data.TreeAsync(owner);

        Assert.Equal((before.StorageId, file.ItemId), (after.StorageId, Assert.Single(after.Files).FileId));
    }

    [Fact]
    public async Task TwoFirstOpeningsAtOnceStoreOneIdentifier()
    {
        var owner = await data.OwnerAsync();

        var opened = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => data.TreeAsync(owner)));

        Assert.Single(opened.Select(storage => storage.StorageId).Distinct());
    }

    [Fact]
    public async Task TwoFirstItemsAtOnceStoreOneIdentifier()
    {
        var owner = await data.OwnerAsync();

        await Task.WhenAll(data.FileAsync(owner, "One"), data.FolderAsync(owner, "Two"));

        await using var query = data.Store.QuerySession();
        Assert.Single(await query.Events.QueryRawEventDataOnly<StorageCreated>().ToListAsync(Token));
    }

    [Fact]
    public async Task FileIsReadWithItsBodyAndBlocks()
    {
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner, "Memo", "Run *now*.");

        var read = (await Storages.GetFileAsync(owner, file.ItemId, Token)).Value!;

        Assert.Equal(("Memo", "Run *now*.", true), (read.File.Title, read.Body, read.BodyBlocks.Count > 0));
    }

    [Fact]
    public async Task NewFileWasChangedWhenItWasCreated()
    {
        var owner = await data.OwnerAsync();
        await data.FileAsync(owner);

        var file = Assert.Single((await data.TreeAsync(owner)).Files);

        Assert.Equal(file.CreatedAtUtc, file.ChangedAtUtc);
    }

    [Fact]
    public async Task EditedFileShowsWhenItWasChanged()
    {
        var owner = await data.OwnerAsync();
        var saved = await data.FileAsync(owner);
        factory.Clock.Advance(TimeSpan.FromHours(1));
        await data.Commands.EditFileAsync(owner, Guid.NewGuid(), saved.ItemId,
            new StorageItemEdit(saved.Version, "Orders", "Hold."), Token);

        var file = Assert.Single((await data.TreeAsync(owner)).Files);

        Assert.InRange(file.ChangedAtUtc - file.CreatedAtUtc, TimeSpan.FromHours(1), TimeSpan.FromHours(1.1));
    }

    [Fact]
    public async Task RenamedFolderShowsWhenItWasChanged()
    {
        var owner = await data.OwnerAsync();
        var saved = await data.FolderAsync(owner);
        factory.Clock.Advance(TimeSpan.FromHours(1));
        await data.Commands.RenameFolderAsync(owner, Guid.NewGuid(), saved.ItemId,
            new StorageItemEdit(saved.Version, "Plans"), Token);

        var folder = Assert.Single((await data.TreeAsync(owner)).Folders);

        Assert.InRange(folder.ChangedAtUtc - folder.CreatedAtUtc, TimeSpan.FromHours(1), TimeSpan.FromHours(1.1));
    }

    [Fact]
    public async Task MovingAFileIsNotAChange()
    {
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        var saved = await data.FileAsync(owner);
        factory.Clock.Advance(TimeSpan.FromHours(1));
        await data.Commands.MoveAsync(owner, StorageAction.MoveFile, Guid.NewGuid(), saved.ItemId,
            new StorageItemMove(saved.Version, folder.ItemId, 0, 0), Token);

        var file = Assert.Single((await data.TreeAsync(owner)).Files);

        Assert.Equal(file.CreatedAtUtc, file.ChangedAtUtc);
    }

    [Fact]
    public async Task UnknownFileIsNotFound()
    {
        var owner = await data.OwnerAsync();

        Assert.Equal(StorageOutcome.NotFound, (await Storages.GetFileAsync(owner, Guid.NewGuid(), Token)).Outcome);
    }

    [Fact]
    public async Task PreviewOfANewFileRefusesPictures()
    {
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();

        var result = await Storages.PreviewBodyAsync(owner, null, News.NewsTestData.Embed(picture), Token);

        Assert.Equal(StorageOutcome.MediaNotAllowed, result.Outcome);
    }

    private async Task<(CharacterSummary Character, Application.Networks.NetworkSummary Group)> CharacterWithGroupAsync()
    {
        var inboxes = await data.Roster.CreateNetworkAsync("dock");
        var group = await data.Roster.CreateNetworkAsync("crew");
        return (await data.Roster.CreateCharacterInAsync("Kira", inboxes, true, group), group);
    }

    private async Task SetGroupAsync(CharacterSummary character, Application.Networks.NetworkSummary group, bool has)
    {
        var current = (await data.Roster.Characters.GetCharacterAsync(character.CharacterId, Token))!;
        var others = current.NetworkIds.Where(id => id != group.NetworkId);
        var definition = CharacterDefinitions.From(current) with
        {
            NetworkIds = has ? [.. others, group.NetworkId] : [.. others]
        };
        var result = await data.Roster.Characters.UpdateCharacterAsync(current.CharacterId, current.Version, definition, Token);
        Assert.NotNull(result.Value);
    }
}
