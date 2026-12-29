using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.Storages;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Which inboxes and Storages a hacker can reach (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class BreachNodeServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachTestData _data = new(factory);
    private readonly NetworkSignInTestData _signIn = new(factory);
    private readonly StorageTestData _storages = new(factory);

    private Guid _networkId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IBreachNodeService Nodes => factory.Services.GetRequiredService<IBreachNodeService>();

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _networkId = (await _data.NetworkAsync()).NetworkId;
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
        var folder = await _storages.FolderAsync(OwnerOf(target));
        await _storages.Commands.RemoveAsync(OwnerOf(target), StorageAction.RemoveFolder, Guid.NewGuid(), folder.ItemId,
            folder.Version, Token);

        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task StorageIsListedUnderTheInboxAddress()
    {
        await _storages.FileAsync(OwnerOf(await TargetAsync(inbox: "raven")));

        Assert.Equal([(BreachNodeKind.Inbox, "#raven@enemy"), (BreachNodeKind.Storage, "#raven@enemy")], await ListAsync());
    }

    [Fact]
    public async Task StorageOfACharacterWithNoOpenInboxIsListedUnderItsOwnIdentifier()
    {
        var target = await TargetAsync();
        await _storages.FileAsync(OwnerOf(target));
        var storageId = (await _storages.TreeAsync(OwnerOf(target))).StorageId;

        Assert.Equal([(BreachNodeKind.Storage, $"#{storageId:D}@enemy")], await ListAsync());
    }

    [Fact]
    public async Task StorageOfACharacterThatLostTheNetworkIsNotListed()
    {
        var target = await TargetAsync();
        await _storages.FileAsync(OwnerOf(target));
        await _signIn.ChangeAsync(target, definition => definition with { NetworkIds = [] });

        Assert.Empty(await ListAsync());
    }

    [Theory]
    [InlineData(CharacterStatus.Retired)]
    [InlineData(CharacterStatus.Dead)]
    public async Task CharacterThatIsNotActiveIsNotListed(CharacterStatus status)
    {
        var target = await TargetAsync(inbox: "raven");
        await _signIn.ChangeAsync(target, definition => definition with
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
        var other = await _data.NetworkAsync(code: "other");

        Assert.Empty(await Nodes.ListAsync(new OpenBreach(Guid.NewGuid(), Guid.NewGuid(), other.NetworkId), Token));
    }

    [Fact]
    public async Task OwnInboxAndStorageAreNotListed()
    {
        var hacker = await TargetAsync(inbox: "raven");
        await _storages.FileAsync(OwnerOf(hacker));

        Assert.Empty(await ListAsync(hacker.CharacterId));
    }

    [Fact]
    public async Task ListedNodeIsFound()
    {
        await TargetAsync(inbox: "raven");
        var node = Assert.Single(await Nodes.ListAsync(Breach(), Token));

        Assert.Equal(node, await Nodes.FindAsync(Breach(), BreachNodeKind.Inbox, node.NodeId, Token));
    }

    [Fact]
    public async Task UnlistedNodeIsMissing()
    {
        var target = await TargetAsync(inbox: "raven", dayIndexes: 1);

        Assert.Null(await Nodes.FindAsync(Breach(), BreachNodeKind.Inbox, target.Inboxes.Single().InboxId, Token));
    }

    [Fact]
    public async Task NodeOfTheOtherKindIsMissing()
    {
        await TargetAsync(inbox: "raven");
        var node = Assert.Single(await Nodes.ListAsync(Breach(), Token));

        Assert.Null(await Nodes.FindAsync(Breach(), BreachNodeKind.Storage, node.NodeId, Token));
    }

    [Fact]
    public async Task NodesHoldNeitherTheNameNorTheIdentifierOfTheirCharacter()
    {
        var target = await TargetAsync(inbox: "raven");
        await _storages.FileAsync(OwnerOf(target));

        var nodes = await Nodes.ListAsync(Breach(), Token);

        Assert.DoesNotContain(nodes, node => node.NodeId == target.CharacterId
                                             || node.Label.Contains(target.Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A character of the breached network, registered for today unless told otherwise.</summary>
    private async Task<CharacterSummary> TargetAsync(string? inbox = null, bool isInboxOpen = true, params int[] dayIndexes)
    {
        var signedUp = await _signIn.SignedUpAsync("Mira Sol", dayIndexes);
        return await _signIn.ChangeAsync(signedUp.Character, definition => definition with
        {
            NetworkIds = [_networkId],
            Inboxes = inbox is null ? [] : [new InboxInput(_networkId, isInboxOpen, inbox)]
        });
    }

    private StorageOwner OwnerOf(CharacterSummary character) => new(character.CharacterId, _networkId);

    private OpenBreach Breach(Guid? hackerId = null) => new(Guid.NewGuid(), hackerId ?? Guid.NewGuid(), _networkId);

    private async Task<(BreachNodeKind Kind, string Label)[]> ListAsync(Guid? hackerId = null) =>
        [.. (await Nodes.ListAsync(Breach(hackerId), Token)).Select(node => (node.Kind, node.Label))];
}
