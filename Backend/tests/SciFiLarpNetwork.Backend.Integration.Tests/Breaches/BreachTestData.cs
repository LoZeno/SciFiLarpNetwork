using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>
/// Hackers at the hacking access of networks they do not have. The cookies of a <see cref="SignedInCharacter"/> made here
/// are those of the hacking device.
/// </summary>
internal sealed class BreachTestData(AdministratorAuthenticationFactory factory)
{
    public const string SessionPath = $"{DevicePath}/hacking-session";

    public const string BreachPath = $"{DevicePath}/breach";

    private const string UserName = "vex.v";

    public HackingChallengeTestData Challenges { get; } = new(factory);

    public ContactsTestData Characters => Challenges.Characters;

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    private IDeviceRegistrationService Devices => factory.Services.GetRequiredService<IDeviceRegistrationService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task<NetworkSummary> NetworkAsync(int level = 1, string code = "enemy") =>
        (await Networks.CreateNetworkAsync(code,
            new NetworkDefinition($"Network {code}", null, NetworkTheme.Red, level), Token)).Value!;

    public async Task<NetworkSummary> FindNetworkAsync(string code) =>
        (await Networks.GetNetworksAsync(includeDisabled: false, Token)).Single(network => network.Code == code);

    public async Task DisableAsync(NetworkSummary network) =>
        Assert.Equal(NetworkOutcome.Succeeded, (await Networks.DisableNetworkAsync(network.NetworkId, Token)).Outcome);

    /// <summary>Asks for the hacking access from the device whose cookie is given.</summary>
    public Task<HttpResponseMessage> AccessAsync(SignedInCharacter hacker, Guid networkId, object proof) =>
        Characters.SendAsync(hacker, HttpMethod.Post, $"{DevicePath}/networks/{networkId:D}/hacking-access", proof);

    public Task<HttpResponseMessage> AccessWithCardAsync(SignedInCharacter hacker, Guid networkId) =>
        AccessAsync(hacker, networkId, new { accessCode = hacker.CardCode });

    /// <summary>The character in front of a new device of the network, with nobody signed in on it.</summary>
    public async Task<SignedInCharacter> AtDeviceAsync(SignedInCharacter character, params NetworkSummary[] networks) =>
        character with
        {
            Cookies = await Characters.DeviceAsync($"Console {Guid.NewGuid():N}",
                [.. networks.Select(network => network.NetworkId)])
        };

    /// <summary>Identifies the hacker with the access card on a new device of the network.</summary>
    public async Task<SignedInCharacter> HackingAsync(SignedInCharacter hacker, NetworkSummary network) =>
        await IdentifiedAsync(await AtDeviceAsync(hacker, network), network);

    /// <summary>Identifies the hacker with the access card on the device already in front of them.</summary>
    public async Task<SignedInCharacter> IdentifiedAsync(SignedInCharacter hacker, NetworkSummary network)
    {
        using var response = await AccessWithCardAsync(hacker, network.NetworkId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = CookieOf(response, "hacking-session")!;
        return hacker with { Cookies = $"{hacker.Cookies.Split(';')[0]}; hacking-session={cookie}" };
    }

    /// <summary>Identifies a new hacker by username and password, on a new device of a network they have.</summary>
    public async Task<SignedInCharacter> HackingWithPasswordAsync(NetworkSummary network)
    {
        const string password = "first-password";
        var character = await Challenges.HackerAsync("Vex");
        await CreateCredentialsAsync(character, password);
        await new NetworkSignInTestData(factory).ChangeAsync(character.Summary,
            definition => definition with { NetworkIds = [network.NetworkId] });
        var device = await AtDeviceAsync(character, network);
        using var access = await AccessAsync(device, network.NetworkId, new { userName = UserName, password });
        return device with { Cookies = $"{device.Cookies}; hacking-session={CookieOf(access, "hacking-session")}" };
    }

    /// <summary>Creates the credentials of <see cref="HackingWithPasswordAsync"/>, or replaces them.</summary>
    public async Task CreateCredentialsAsync(SignedInCharacter character, string password)
    {
        var networkId = Characters.NetworkId;
        var device = character with { Cookies = await Characters.DeviceAsync($"Home {Guid.NewGuid():N}", networkId) };
        using var response = await SendAsync(device, HttpMethod.Post, $"{DevicePath}/networks/{networkId:D}/credentials",
            new { accessCode = character.CardCode, userName = UserName, password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Takes the network from the only device that has it alone.</summary>
    public async Task TakeNetworkFromDeviceAsync(NetworkSummary network)
    {
        var device = await DeviceOfAsync(network);
        var result = await Devices.ChangeNetworksAsync(device.DeviceId, device.Version, [Characters.NetworkId], Token);
        Assert.Equal(DeviceOutcome.Succeeded, result.Outcome);
    }

    /// <summary>Unregisters the only device that has the network alone.</summary>
    public async Task UnregisterDeviceAsync(NetworkSummary network) =>
        Assert.Equal(DeviceOutcome.Succeeded,
            await Devices.UnregisterAsync((await DeviceOfAsync(network)).DeviceId, Token));

    /// <summary>A hacker with an open breach of a network without protection.</summary>
    public async Task<SignedInCharacter> BreachedAsync(NetworkSummary? network = null) =>
        await HackingAsync(await Challenges.HackerAsync(), network ?? await NetworkAsync(level: 0));

    /// <summary>Wins the challenge of the network.</summary>
    public async Task WinAsync(SignedInCharacter hacker, NetworkSummary network)
    {
        using var response = await Challenges.WinAsync(hacker,
            await Challenges.StartedAsync(hacker, network.NetworkId, target: "network"));
        Assert.Equal("succeeded", (await HackingChallengeTestData.SnapshotAsync(response)).Outcome);
    }

    public Task<HttpResponseMessage> SendAsync(SignedInCharacter hacker, HttpMethod method, string path, object? payload = null) =>
        Characters.SendAsync(hacker, method, path, payload);

    public async Task<ErrorSnapshot> RefusalAsync(SignedInCharacter hacker, HttpMethod method, string path, object? payload = null)
    {
        using var response = await SendAsync(hacker, method, path, payload);
        return await ErrorAsync(response);
    }

    public async Task<HttpStatusCode> StatusAsync(SignedInCharacter hacker, string path)
    {
        using var response = await SendAsync(hacker, HttpMethod.Get, path);
        return response.StatusCode;
    }

    public async Task LeaveAsync(SignedInCharacter hacker) =>
        (await SendAsync(hacker, HttpMethod.Delete, SessionPath)).Dispose();

    /// <summary>What the server's sweep does once a minute, also right after it starts.</summary>
    public Task SweepAsync() => factory.Services.GetRequiredService<HackingSessionSweep>().SweepAsync(Token);

    /// <returns>Why each ended breach of the network by the hacker ended, oldest first.</returns>
    public async Task<HackingSessionEndReason[]> EndReasonsAsync(SignedInCharacter hacker, NetworkSummary network) =>
        [.. (await EventsAsync(hacker, network)).OfType<BreachEnded>().Select(ended => ended.Reason)];

    public async Task<object[]> EventsAsync(SignedInCharacter hacker, NetworkSummary network) =>
        [.. (await factory.LoadStreamEventsAsync(BreachRules.StreamId(hacker.Summary.CharacterId, network.NetworkId)))
            .Select(e => e.Data)];

    private async Task<RegisteredDevice> DeviceOfAsync(NetworkSummary network) =>
        (await factory.Services.GetRequiredService<IDeviceListService>().GetDevicesAsync(Token))
        .Single(device => device.NetworkIds.SequenceEqual([network.NetworkId]));

    /// <returns>The value of a cookie the response sets; <see langword="null"/> when it sets none of that name.</returns>
    public static string? CookieOf(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(value => value.StartsWith($"{name}=", StringComparison.Ordinal))
                ?.Split(';')[0][(name.Length + 1)..]
            : null;
}
