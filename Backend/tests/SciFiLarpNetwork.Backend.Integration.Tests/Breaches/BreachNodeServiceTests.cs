using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Which inboxes and Storages a hacker can reach (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class BreachNodeServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachNodeTestData _data = new(factory);

    private Guid _networkId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IBreachNodeService Nodes => factory.Services.GetRequiredService<IBreachNodeService>();

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _networkId = (await _data.Breaches.NetworkAsync()).NetworkId;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OpenInboxWithNoMessagesIsListed()
    {
        await TargetAsync(inbox: "raven");

        Assert.Equal([(BreachNodeKind.Inbox, "#raven@enemy")], await ListAsync());
    }

    [Fact]
    public async Task ClosedInboxIsNotListed()
    {
        await TargetAsync(inbox: "raven", isInboxOpen: false);

        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task EmptyStorageIsNotListed()
    {
        var target = await TargetAsync();
        var folder = await _data.Storages.FolderAsync(OwnerOf(target));
        await _data.Storages.Commands.RemoveAsync(OwnerOf(target), StorageAction.RemoveFolder, Guid.NewGuid(), folder.ItemId,
            folder.Version, Token);

        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task StorageIsListedUnderTheInboxAddress()
    {
        await _data.Storages.FileAsync(OwnerOf(await TargetAsync(inbox: "raven")));

        Assert.Equal([(BreachNodeKind.Inbox, "#raven@enemy"), (BreachNodeKind.Storage, "#raven@enemy")], await ListAsync());
    }

    [Fact]
    public async Task StorageOfACharacterWithNoOpenInboxIsListedUnderItsOwnIdentifier()
    {
        var target = await TargetAsync();
        await _data.Storages.FileAsync(OwnerOf(target));
        var storageId = (await _data.Storages.TreeAsync(OwnerOf(target))).StorageId;

        Assert.Equal([(BreachNodeKind.Storage, $"#{storageId:D}@enemy")], await ListAsync());
    }

    [Fact]
    public async Task StorageOfACharacterThatLostTheNetworkIsNotListed()
    {
        var target = await TargetAsync();
        await _data.Storages.FileAsync(OwnerOf(target));
        await _data.SignIn.ChangeAsync(target, definition => definition with { NetworkIds = [] });

        Assert.Empty(await ListAsync());
    }

    [Theory]
    [InlineData(CharacterStatus.Retired)]
    [InlineData(CharacterStatus.Dead)]
    public async Task CharacterThatIsNotActiveIsNotListed(CharacterStatus status)
    {
        var target = await TargetAsync(inbox: "raven");
        await _data.SignIn.ChangeAsync(target, definition => definition with
        {
            Status = status,
            DeathDate = status == CharacterStatus.Dead ? new DateOnly(2026, 5, 1) : null
        });

        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task CharacterRegisteredForAnotherDayOnlyIsNotListed()
    {
        await TargetAsync(inbox: "raven", dayIndexes: 1);

        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task InboxOfAnotherNetworkIsNotListed()
    {
        await TargetAsync(inbox: "raven");
        var other = await _data.Breaches.NetworkAsync(code: "other");

        Assert.Empty((await Nodes.GetPageAsync(new OpenBreach(Guid.NewGuid(), Guid.NewGuid(), other.NetworkId),
            cancellationToken: Token)).Nodes);
    }

    [Fact]
    public async Task OwnInboxAndStorageAreNotListed()
    {
        var hacker = await TargetAsync(inbox: "raven");
        await _data.Storages.FileAsync(OwnerOf(hacker));

        Assert.Empty(await ListAsync(hacker.CharacterId));
    }

    [Fact]
    public async Task StorageStoredBeforeItHadLevelsIsListedWithoutProtection()
    {
        await _data.FilledStorageAsync(OwnerOf(await TargetAsync()), level: 2);
        await using (var session = _data.Storages.Store.LightweightSession())
        {
            session.QueueSqlCommand(
                $"update {_data.Storages.Store.Options.Schema.For<StorageDocument>()} set data = data - 'ProtectionLevel' - 'LevelRaisedVersion'");
            await session.SaveChangesAsync(Token);
        }

        Assert.Equal([0], (await Nodes.GetPageAsync(Breach(), cancellationToken: Token)).Nodes.Select(node => node.Level));
    }

    private Task<CharacterSummary> TargetAsync(string? inbox = null, bool isInboxOpen = true, params int[] dayIndexes) =>
        _data.TargetAsync(_networkId, inbox, isInboxOpen, dayIndexes: dayIndexes);

    private StorageOwner OwnerOf(CharacterSummary character) => new(character.CharacterId, _networkId);

    private OpenBreach Breach(Guid? hackerId = null) => new(Guid.NewGuid(), hackerId ?? Guid.NewGuid(), _networkId);

    private async Task<(BreachNodeKind Kind, string Label)[]> ListAsync(Guid? hackerId = null) =>
        [.. (await Nodes.GetPageAsync(Breach(hackerId), cancellationToken: Token)).Nodes.Select(node => (node.Kind, node.Label))];
}
