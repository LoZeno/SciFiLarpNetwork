using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Storages;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Characters with an inbox or a Storage on a breached network, and hackers who go after them.</summary>
internal sealed class BreachNodeTestData(AdministratorAuthenticationFactory factory)
{
    public const string NodesPath = $"{BreachTestData.BreachPath}/nodes";

    public BreachTestData Breaches { get; } = new(factory);

    public NetworkSignInTestData SignIn { get; } = new(factory);

    public StorageTestData Storages { get; } = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A character of the network, registered for today unless told otherwise.</summary>
    public async Task<CharacterSummary> TargetAsync(Guid networkId, string? inbox = null, bool isInboxOpen = true,
        int level = 0, string name = "Mira Sol", params int[] dayIndexes)
    {
        var signedUp = await SignIn.SignedUpAsync(name, dayIndexes);
        return await SignIn.ChangeAsync(signedUp.Character, definition => definition with
        {
            NetworkIds = [networkId],
            Inboxes = inbox is null ? [] : [new InboxInput(networkId, isInboxOpen, inbox, level)]
        });
    }

    public Task<CharacterSummary> SetInboxAsync(CharacterSummary character, int? level = null, bool isOpen = true) =>
        SignIn.ChangeAsync(character, definition => definition with
        {
            Inboxes =
            [
                .. character.Inboxes.Select(inbox => new InboxInput(inbox.NetworkId, isOpen, inbox.Name, level))
            ]
        });

    /// <summary>Puts a file in the Storage and gives the Storage the level.</summary>
    /// <returns>The node's identifier.</returns>
    public async Task<Guid> FilledStorageAsync(StorageOwner owner, int level = 0)
    {
        await Storages.FileAsync(owner);
        await SetStorageLevelAsync(owner, level);
        return (await Storages.StoredAsync(owner))!.StorageId;
    }

    public async Task SetStorageLevelAsync(StorageOwner owner, int level)
    {
        var expectedVersion = (await Storages.StoredAsync(owner))!.LevelVersion;
        var changed = await factory.Services.GetRequiredService<ICharacterStorageLevelService>()
            .SetLevelAsync(owner.CharacterId, owner.NetworkId, new StorageLevelChange(expectedVersion, level), Token);
        Assert.Equal(RosterOutcome.Succeeded, changed.Outcome);
    }

    public async Task<SirenDocument> ListAsync(SignedInCharacter hacker, string query = "")
    {
        using var response = await Breaches.SendAsync(hacker, HttpMethod.Get, NodesPath + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <returns>The kind and label of the nodes on the page, and whether each has a padlock and is open.</returns>
    public async Task<NodeSnapshot[]> NodesAsync(SignedInCharacter hacker, string query = "") =>
    [
        .. (await ListAsync(hacker, query)).Entities().Select(entity => entity.GetProperty("properties")).Select(node =>
            new NodeSnapshot(Text(node, "kind"), Text(node, "label"), node.GetProperty("isProtected").GetBoolean(),
                node.GetProperty("isOpen").GetBoolean()))
    ];

    public async Task<bool> IsOpenAsync(SignedInCharacter hacker, Guid nodeId) =>
        await Breaches.StatusAsync(hacker, $"{NodesPath}/{nodeId:D}") == HttpStatusCode.OK;

    public async Task OpenAsync(SignedInCharacter hacker, Guid nodeId)
    {
        using var response = await Breaches.SendAsync(hacker, HttpMethod.Post, $"{NodesPath}/{nodeId:D}/open");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public Task<ErrorSnapshot> OpenRefusalAsync(SignedInCharacter hacker, Guid nodeId) =>
        Breaches.RefusalAsync(hacker, HttpMethod.Post, $"{NodesPath}/{nodeId:D}/open");

    /// <summary>Wins a challenge of the node.</summary>
    /// <param name="target"><c>inbox</c> or <c>storage</c>.</param>
    public async Task WinAsync(SignedInCharacter hacker, Guid nodeId, string target = "inbox")
    {
        using var response = await Breaches.Challenges.WinAsync(hacker,
            await Breaches.Challenges.StartedAsync(hacker, nodeId, target: target));
        Assert.Equal("succeeded", (await HackingChallengeTestData.SnapshotAsync(response)).Outcome);
    }

    private static string Text(System.Text.Json.JsonElement node, string name) => node.GetProperty(name).GetString()!;
}

internal sealed record NodeSnapshot(string Kind, string Label, bool IsProtected, bool IsOpen);
