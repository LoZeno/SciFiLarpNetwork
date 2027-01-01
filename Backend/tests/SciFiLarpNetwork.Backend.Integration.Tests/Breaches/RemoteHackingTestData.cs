using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>A hacker, Kira, signed in to the default network, which other devices may bridge to more networks (SPEC-50).</summary>
internal sealed class RemoteHackingTestData(AdministratorAuthenticationFactory factory, BreachTestData breaches)
{
    public const string NetworksPath = $"{DevicePath}/computer/remote-networks";

    public const string RemoteBreachPath = $"{DevicePath}/remote-breach";

    /// <summary>The device Kira is signed in on after <see cref="SignedInAsync"/>.</summary>
    public const string OwnTerminal = "Terminal of Kira";

    private const string Bridge = "Bridge";

    public BreachTestData Breaches => breaches;

    private IDeviceRegistrationService Devices => factory.Services.GetRequiredService<IDeviceRegistrationService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <param name="hackingLevel">At least 1.</param>
    public Task<SignedInCharacter> SignedInAsync(int hackingLevel = 1) =>
        breaches.Challenges.SkilledAsync("Kira",
            [GameFlag.AccessHacking, GameFlag.GivesRemoteHacking, .. Enumerable.Repeat(GameFlag.ImprovesHacking, hackingLevel - 1)]);

    /// <summary>Another device that has the signed-in network and the other one.</summary>
    public Task BridgeAsync(NetworkSummary network, string name = Bridge) =>
        breaches.Characters.DeviceAsync(name, breaches.Characters.NetworkId, network.NetworkId);

    /// <returns>A hacker who opened the network through a new bridge.</returns>
    public async Task<SignedInCharacter> BreachedAsync(NetworkSummary network)
    {
        var hacker = await SignedInAsync();
        await BridgeAsync(network);
        await OpenAtOnceAsync(hacker, network);
        return hacker;
    }

    public Task RemoveBridgeAsync() => ChangeDeviceAsync(Bridge, breaches.Characters.NetworkId);

    /// <summary>Changes the networks of the device of that name.</summary>
    public async Task ChangeDeviceAsync(string name, params Guid[] networkIds)
    {
        var device = (await factory.Services.GetRequiredService<IDeviceListService>().GetDevicesAsync(Token))
            .Single(registered => registered.Name == name);
        var changed = await Devices.ChangeNetworksAsync(device.DeviceId, device.Version, networkIds, Token);
        Assert.Equal(DeviceOutcome.Succeeded, changed.Outcome);
    }

    /// <summary>Opens the network through a bridge that is there already, by a challenge when it needs one.</summary>
    public async Task OpenAsync(SignedInCharacter hacker, NetworkSummary network)
    {
        using var response = await breaches.Challenges.StartAsync(hacker, network.NetworkId, target: "network");
        if (response.StatusCode == HttpStatusCode.Created)
        {
            using var won = await breaches.Challenges.WinAsync(hacker,
                await HackingChallenges.HackingChallengeTestData.SnapshotAsync(response));
            Assert.Equal(HttpStatusCode.OK, won.StatusCode);
            return;
        }

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>Opens the network without a challenge, and leaves the settings as they were.</summary>
    public async Task OpenAtOnceAsync(SignedInCharacter hacker, NetworkSummary network)
    {
        var settings = (await factory.Services.GetRequiredService<IGameSettingsService<HackingSettings>>().GetAsync(Token)).Values;
        await breaches.Challenges.SaveSettingsAsync(settings with { RemoteDifficultyBonus = 0 });
        await OpenAsync(hacker, network);
        await breaches.Challenges.SaveSettingsAsync(settings);
    }

    public async Task<SirenDocument> NetworksAsync(SignedInCharacter hacker)
    {
        using var response = await breaches.SendAsync(hacker, HttpMethod.Get, NetworksPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<string?[]> NetworkNamesAsync(SignedInCharacter hacker) =>
    [
        .. (await NetworksAsync(hacker)).Entities()
            .Select(entity => entity.GetProperty("properties").GetProperty("name").GetString())
    ];

    public async Task UploadBackgroundImageAsync(NetworkSummary network, byte[] content)
    {
        var current = (await factory.Services.GetRequiredService<INetworkService>().GetNetworkAsync(network.NetworkId, Token))!;
        var changed = await factory.Services.GetRequiredService<INetworkBackgroundImageService>()
            .SetBackgroundImageAsync(network.NetworkId, current.Version, content, Token);
        Assert.Equal(NetworkOutcome.Succeeded, changed.Outcome);
    }

    /// <summary>Ends the remote breach as <b>Leave</b> does.</summary>
    public async Task LeaveAsync(SignedInCharacter hacker)
    {
        using var response = await breaches.SendAsync(hacker, HttpMethod.Delete, RemoteBreachPath);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public Task<HttpStatusCode> BreachStatusAsync(SignedInCharacter hacker) =>
        breaches.StatusAsync(hacker, BreachTestData.BreachPath);

    /// <returns>The start of the hacker's latest challenge.</returns>
    public async Task<HackingChallengeStarted> LastStartAsync(SignedInCharacter hacker) =>
        (await breaches.Challenges.EventsAsync(hacker)).OfType<HackingChallengeStarted>().Last();

    /// <returns>The difficulty of a challenge on the target, which is given up.</returns>
    public async Task<int> DifficultyAsync(SignedInCharacter hacker, Guid targetId, string target)
    {
        var challenge = await breaches.Challenges.StartedAsync(hacker, targetId, target: target);
        (await breaches.Challenges.GiveUpAsync(hacker, challenge)).Dispose();
        return (await LastStartAsync(hacker)).Difficulty;
    }

    public async Task<ErrorSnapshot> StartRefusalAsync(SignedInCharacter hacker, Guid targetId, string target = "network",
        string? plugCode = null)
    {
        using var response = await breaches.Challenges.StartAsync(hacker, targetId, plugCode, target: target);
        return await ErrorAsync(response);
    }
}
