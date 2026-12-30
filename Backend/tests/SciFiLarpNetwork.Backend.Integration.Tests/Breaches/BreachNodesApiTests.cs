using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>The list of nodes of a breached network, and what no request can reach (WEBFORM-16).</summary>
[Collection("Breaches database")]
public sealed class BreachNodesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Missing = new(HttpStatusCode.NotFound, "errors.notFound");
    private static readonly ErrorSnapshot Closed = new(HttpStatusCode.Unauthorized, "errors.breachEnded");

    private readonly BreachNodeTestData _data = new(factory);

    private NetworkSummary _network = null!;
    private SignedInCharacter _hacker = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _network = await _data.Breaches.NetworkAsync(level: 0);
        _hacker = await _data.Breaches.BreachedAsync(_network);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ListShowsAddressKindAndPadlock()
    {
        var target = await TargetAsync("raven");
        await _data.FilledStorageAsync(OwnerOf(target), level: 2);

        Assert.Equal(
            [new NodeSnapshot("inbox", "#raven@enemy", false, false), new NodeSnapshot("storage", "#raven@enemy", true, false)],
            await _data.NodesAsync(_hacker));
    }

    [Fact]
    public async Task BreachLinksToItsNodes()
    {
        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, BreachTestData.BreachPath);

        Assert.Equal(BreachNodeTestData.NodesPath,
            (await ReadAsync(response)).LinkHref("urn:scifilarnetwork:rels:breach-nodes"));
    }

    [Theory]
    [InlineData("", 1, 20, false, true)]
    [InlineData("?page=2", 2, 2, true, false)]
    [InlineData("?page=9", 2, 2, true, false)]
    [InlineData("?page=0", 1, 20, false, true)]
    public async Task ListHasTwentyNodesPerPage(string query, int page, int count, bool hasPrevious, bool hasNext)
    {
        await CrowdAsync();

        var list = await _data.ListAsync(_hacker, query);

        Assert.Equal((page, 2, 22, count, hasPrevious, hasNext),
            (list.Property("pageNumber").GetInt32(), list.Property("pageCount").GetInt32(),
                list.Property("totalCount").GetInt32(), list.Entities().Length, list.LinkHref("prev") is not null,
                list.LinkHref("next") is not null));
    }

    [Fact]
    public async Task NextPageKeepsTheSearch()
    {
        await CrowdAsync();

        Assert.Equal($"{BreachNodeTestData.NodesPath}?page=2&search=%23crew",
            (await _data.ListAsync(_hacker, "?search=%23crew")).LinkHref("next"));
    }

    [Theory]
    [InlineData("RAVEN", "#raven@enemy")]
    [InlineData("%23vi", "#viper@enemy")]
    [InlineData("%20viper%20", "#viper@enemy")]
    [InlineData("nobody")]
    public async Task SearchFindsPartsOfAddressesInAnyCase(string search, params string[] expected)
    {
        await TargetAsync("raven");
        await TargetAsync("viper");

        Assert.Equal(expected, (await _data.NodesAsync(_hacker, $"?search={search}")).Select(node => node.Label));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, 3)]
    public async Task LevelIsANumberOnlyWhileHackersSeeLevels(bool showsLevels, int? expected)
    {
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showsLevels });
        await TargetAsync("raven", level: 3);

        Assert.Equal(expected, NumberIn(Assert.Single((await _data.ListAsync(_hacker)).Entities()).GetProperty("properties"),
            "protectionLevel"));
    }

    [Fact]
    public async Task OpenNodeDoesNotTellItsLevel()
    {
        var node = InboxOf(await TargetAsync("raven", level: 1));
        await _data.WinAsync(_hacker, node);

        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, $"{BreachNodeTestData.NodesPath}/{node:D}");

        Assert.Null(NumberIn((await ReadAsync(response)).Root.GetProperty("properties"), "protectionLevel"));
    }

    [Theory]
    [InlineData(false, "open-node")]
    [InlineData(true, null)]
    public async Task OnlyANodeWithoutProtectionOffersToOpenAtOnce(bool isProtected, string? expected)
    {
        await TargetAsync("raven", level: isProtected ? 1 : 0);

        Assert.Equal(expected is not null, (await _data.ListAsync(_hacker)).EntityActionHref(0, "open-node") is not null);
    }

    [Fact]
    public async Task ProtectedNodeDoesNotOpenWithoutAChallenge()
    {
        var node = InboxOf(await TargetAsync("raven", level: 1));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.nodeProtected"),
            await _data.OpenRefusalAsync(_hacker, node));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task NodeThatWasNotOpenedIsNotShown(int level)
    {
        var node = InboxOf(await TargetAsync("raven", level: level));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.nodeNotOpen"),
            await _data.Breaches.RefusalAsync(_hacker, HttpMethod.Get, $"{BreachNodeTestData.NodesPath}/{node:D}"));
    }

    [Fact]
    public async Task InboxOfAnotherNetworkIsNotReached()
    {
        var other = await _data.Breaches.NetworkAsync(level: 0, code: "other");
        var node = InboxOf(await _data.TargetAsync(other.NetworkId, "raven"));

        Assert.Equal(Missing, await _data.OpenRefusalAsync(_hacker, node));
    }

    [Fact]
    public async Task ChallengeOfAnInboxOfAnotherNetworkIsRefused()
    {
        var other = await _data.Breaches.NetworkAsync(level: 0, code: "other");
        var node = InboxOf(await _data.TargetAsync(other.NetworkId, "raven", level: 1));

        Assert.Equal(Missing, await StartRefusalAsync(_hacker, node, "inbox"));
    }

    [Fact]
    public async Task OwnInboxIsNotReached()
    {
        var own = await _data.SignIn.ChangeAsync(_hacker.Summary, definition => definition with
        {
            NetworkIds = [_network.NetworkId],
            Inboxes = [new InboxInput(_network.NetworkId, true, "kira")]
        });

        Assert.Equal(Missing, await _data.OpenRefusalAsync(_hacker, InboxOf(own)));
    }

    [Fact]
    public async Task StorageIsNoTargetOfTheOtherKind()
    {
        var node = await _data.FilledStorageAsync(OwnerOf(await TargetAsync()), level: 1);

        Assert.Equal(Missing, await StartRefusalAsync(_hacker, node, "inbox"));
    }

    [Fact]
    public async Task CharacterSessionReachesNoNode()
    {
        var node = InboxOf(await TargetAsync("raven", level: 1));
        var signedIn = await _data.Breaches.Challenges.HackerAsync("Vex");

        Assert.Equal(Missing, await StartRefusalAsync(signedIn, node, "inbox"));
    }

    public static TheoryData<NodeLoss> Losses => [.. Enum.GetValues<NodeLoss>()];

    [Theory]
    [MemberData(nameof(Losses))]
    public async Task NodeLostAfterItWasListedDoesNotOpen(NodeLoss loss)
    {
        var target = await TargetAsync("raven");
        var node = await NodeToLoseAsync(target, loss, level: 0);
        await LoseAsync(target, loss);

        Assert.Equal(Missing, await _data.OpenRefusalAsync(_hacker, node));
    }

    [Theory]
    [MemberData(nameof(Losses))]
    public async Task NodeLostAfterItWasListedTakesNoChallenge(NodeLoss loss)
    {
        var target = await TargetAsync("raven", level: 1);
        var node = await NodeToLoseAsync(target, loss, level: 1);
        await LoseAsync(target, loss);

        Assert.Equal(Missing, await StartRefusalAsync(_hacker, node, KindOf(loss)));
    }

    [Theory]
    [MemberData(nameof(Losses))]
    public async Task OpenNodeThatIsLostIsNoLongerShown(NodeLoss loss)
    {
        var target = await TargetAsync("raven");
        var node = await NodeToLoseAsync(target, loss, level: 0);
        await _data.OpenAsync(_hacker, node);
        await LoseAsync(target, loss);

        Assert.Equal(Missing,
            await _data.Breaches.RefusalAsync(_hacker, HttpMethod.Get, $"{BreachNodeTestData.NodesPath}/{node:D}"));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("GET", "/{0}")]
    [InlineData("POST", "/{0}/open")]
    public async Task EndedBreachClosesEveryRoute(string method, string route)
    {
        var node = InboxOf(await TargetAsync("raven"));
        await _data.OpenAsync(_hacker, node);
        await _data.Breaches.LeaveAsync(_hacker);

        Assert.Equal(Closed, await _data.Breaches.RefusalAsync(_hacker, new HttpMethod(method),
            BreachNodeTestData.NodesPath + string.Format(null, route, node)));
    }

    [Fact]
    public async Task AnswersSayNothingAboutTheCharacter()
    {
        var target = await TargetAsync("raven");
        await _data.FilledStorageAsync(OwnerOf(target));
        await _data.OpenAsync(_hacker, InboxOf(target));

        var bodies = await BodyAsync(BreachNodeTestData.NodesPath)
                     + await BodyAsync($"{BreachNodeTestData.NodesPath}/{InboxOf(target):D}");

        Assert.DoesNotContain([target.Name, target.CharacterId.ToString("D")],
            secret => bodies.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task NodeHoldsNothingButWhatTheHackerMayKnow()
    {
        await TargetAsync("raven");

        var node = Assert.Single((await _data.ListAsync(_hacker)).Entities()).GetProperty("properties");

        Assert.Empty(node.EnumerateObject().Select(property => property.Name).Except(
            ["nodeId", "kind", "label", "isProtected", "isOpen", "protectionLevel", "cooldownSeconds"]));
    }

    private static Guid InboxOf(CharacterSummary character) => character.Inboxes.Single().InboxId;

    private static int? NumberIn(System.Text.Json.JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.Number
            ? value.GetInt32()
            : null;

    private static string KindOf(NodeLoss loss) => loss == NodeLoss.StorageEmptied ? "storage" : "inbox";

    private Task<CharacterSummary> TargetAsync(string? inbox = null, int level = 0) =>
        _data.TargetAsync(_network.NetworkId, inbox, level: level);

    private StorageOwner OwnerOf(CharacterSummary character) => new(character.CharacterId, _network.NetworkId);

    /// <summary>Eleven characters with an inbox and a Storage each.</summary>
    private async Task CrowdAsync()
    {
        for (var index = 0; index < 11; index++)
        {
            await _data.Storages.FileAsync(OwnerOf(await TargetAsync($"crew{index}")));
        }
    }

    private async Task<ErrorSnapshot> StartRefusalAsync(SignedInCharacter hacker, Guid nodeId, string target)
    {
        using var response = await _data.Breaches.Challenges.StartAsync(hacker, nodeId, target: target);
        return await ErrorAsync(response);
    }

    private async Task<string> BodyAsync(string path)
    {
        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, path);
        return await response.Content.ReadAsStringAsync(Token);
    }

    private async Task<Guid> NodeToLoseAsync(CharacterSummary target, NodeLoss loss, int level) =>
        loss == NodeLoss.StorageEmptied ? await _data.FilledStorageAsync(OwnerOf(target), level) : InboxOf(target);

    private async Task LoseAsync(CharacterSummary target, NodeLoss loss)
    {
        switch (loss)
        {
            case NodeLoss.StorageEmptied:
                var file = Assert.Single((await _data.Storages.StoredAsync(OwnerOf(target)))!.Files);
                await _data.Storages.Commands.RemoveAsync(OwnerOf(target), StorageAction.RemoveFile, Guid.NewGuid(),
                    file.Id, file.Version, Token);
                break;
            case NodeLoss.InboxClosed:
                await _data.SetInboxAsync(target, isOpen: false);
                break;
            case NodeLoss.NetworkLost:
                await _data.SignIn.ChangeAsync(target, definition => definition with { NetworkIds = [], Inboxes = [] });
                break;
            case NodeLoss.CharacterRetired:
                await _data.SignIn.ChangeAsync(target,
                    definition => definition with { Status = CharacterStatus.Retired });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(loss), loss, null);
        }
    }

    public enum NodeLoss
    {
        StorageEmptied,
        InboxClosed,
        NetworkLost,
        CharacterRetired
    }
}
