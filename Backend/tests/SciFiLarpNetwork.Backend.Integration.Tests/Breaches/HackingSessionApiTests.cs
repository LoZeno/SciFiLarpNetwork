using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>What a hacking session opens before its network is breached, and each way it ends (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class HackingSessionApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Closed = new(HttpStatusCode.Unauthorized, "errors.breachEnded");

    private readonly BreachTestData _data = new(factory);
    private readonly NetworkSignInTestData _signIn = new(factory);

    private SignedInCharacter _hacker = null!;
    private NetworkSummary _network = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _network = await _data.NetworkAsync();
        _hacker = await _data.HackingAsync(await _data.Challenges.HackerAsync(), _network);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("character-session")]
    [InlineData("contacts")]
    [InlineData("mailbox")]
    [InlineData("storage")]
    [InlineData("news")]
    [InlineData("datapads")]
    [InlineData("media/5b0f6c3e-9d14-4a7e-8f52-61c7a0be93d4/content")]
    public async Task HackingSessionIsRefusedByThePlayerRoutes(string path)
    {
        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"),
            await _data.RefusalAsync(_hacker, HttpMethod.Get, $"{DevicePath}/{path}"));
    }

    [Fact]
    public async Task HackingSessionIsRefusedByEveryRouteThatChecksTheCharacterSession()
    {
        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"),
            await _data.RefusalAsync(_hacker, HttpMethod.Post, "/local/api/v1/contract-test/character-action"));
    }

    [Fact]
    public async Task BreachRefusesASessionThatHasNotBreachedYet()
    {
        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.networkNotBreached"), await BreachRefusalAsync());
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, 1)]
    public async Task LevelOfTheNetworkIsToldOnlyWhileLevelsShowToHackers(bool showLevels, int? level)
    {
        await _data.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showLevels });

        using var response = await _data.SendAsync(_hacker, HttpMethod.Get, BreachTestData.SessionPath);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(level, body.RootElement.GetProperty("properties").TryGetProperty("protectionLevel", out var told)
            ? told.GetInt32()
            : null);
    }

    [Fact]
    public async Task HackingAccessEndsTheCharacterSessionOnTheDevice()
    {
        var character = await _data.Challenges.HackerAsync("Vex");
        using var response = await _data.AccessWithCardAsync(character, _data.Characters.NetworkId);

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.Unauthorized),
            (response.StatusCode, await _data.StatusAsync(character, $"{DevicePath}/character-session")));
    }

    [Fact]
    public async Task FailedChallengeKeepsTheSession()
    {
        await FailAsync(_hacker);

        Assert.Equal(HttpStatusCode.OK, await SessionStatusAsync());
    }

    [Fact]
    public async Task CooldownBlocksTheCharacterOnEveryDeviceOfTheNetwork()
    {
        await FailAsync(_hacker);
        var elsewhere = await _data.HackingAsync(_hacker, _network);

        using var response = await _data.Challenges.StartAsync(elsewhere, _network.NetworkId, target: "network");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.challengeCooldown"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PlugIsNotAcceptedAtTheNetwork()
    {
        using var response = await _data.Challenges.StartAsync(_hacker, _network.NetworkId, plugCode: "ABC123", target: "network");

        Assert.Equal("errors.plugNotAccepted", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task AnotherNetworkIsNoTargetOfTheSession()
    {
        var other = await _data.NetworkAsync(code: "other");

        using var response = await _data.Challenges.StartAsync(_hacker, other.NetworkId, target: "network");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PageLeftOpenThroughALongCooldownKeepsItsSession()
    {
        for (var minute = 0; minute < 10; minute++)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(1));
            await SessionStatusAsync();
        }

        Assert.Equal(HttpStatusCode.OK, await SessionStatusAsync());
    }

    [Fact]
    public async Task ReloadWithinTwoMinutesGoesOn()
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(119));

        Assert.Equal(HttpStatusCode.OK, await SessionStatusAsync());
    }

    [Fact]
    public async Task TabClosedForTwoMinutesEndsTheSession()
    {
        factory.Clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task LeavingEndsTheSession()
    {
        await _data.LeaveAsync(_hacker);

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task EndOfTheGameDayEndsTheSession()
    {
        _data.Characters.EndGameDay();

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task SignInScreenOnTheDeviceEndsTheSession()
    {
        await _data.SendAsync(_hacker, HttpMethod.Delete, $"{DevicePath}/character-session");

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task NewHackingAccessOnTheDeviceEndsTheSession()
    {
        await _data.IdentifiedAsync(_hacker, _network);

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task SignInOnTheDeviceEndsTheSession()
    {
        (await _data.SendAsync(_hacker, HttpMethod.Post, $"{DevicePath}/networks/{_network.NetworkId:D}/sign-in",
            new { accessCode = _hacker.CardCode })).Dispose();

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task RetiredCharacterLosesTheSession()
    {
        await _signIn.ChangeAsync(_hacker.Summary, definition => definition with { Status = CharacterStatus.Retired });

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task CharacterUnregisteredFromTodayLosesTheSession()
    {
        await _signIn.UnregisterAsync(
            new SignedUpCharacter(_hacker.Event!, _hacker.Summary, _hacker.CardCode!), dayIndex: 0);

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task CardPrintedAgainEndsTheSession()
    {
        await _data.Characters.PrintCardAgainAsync(_hacker);

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task SessionEndedByTheServerIsLogged()
    {
        await _data.Characters.PrintCardAgainAsync(_hacker);
        (await _data.SendAsync(_hacker, HttpMethod.Get, BreachTestData.SessionPath)).Dispose();

        Assert.Single(EndsLogged(": CardPrintedAgain."));
    }

    [Fact]
    public async Task SessionEndedByASecondBreachIsLogged()
    {
        var open = await _data.NetworkAsync(level: 0, code: "open");
        var first = await _data.HackingAsync(_hacker, open);
        await _data.HackingAsync(first, open);

        Assert.Single(EndsLogged(": BreachedAgain."));
    }

    [Fact]
    public async Task LeavingIsNotLogged()
    {
        await _data.LeaveAsync(_hacker);

        Assert.Empty(EndsLogged("."));
    }

    [Fact]
    public async Task SweepWithNoSessionLeavesTheClockAlone()
    {
        await _data.LeaveAsync(_hacker);
        factory.Clock.FirstReadBarrier = new Barrier(1);
        await _data.SweepAsync();

        Assert.NotNull(factory.Clock.FirstReadBarrier);
    }

    [Fact]
    public async Task ReplacedCredentialsEndTheSessionOpenedWithThem()
    {
        var character = await _data.Challenges.HackerAsync("Vex");
        await CreateCredentialsAsync(character, "first-password");
        await _signIn.ChangeAsync(character.Summary, definition => definition with { NetworkIds = [_network.NetworkId] });
        var device = await _data.AtDeviceAsync(character, _network);
        using var access = await _data.AccessAsync(device, _network.NetworkId, new { userName = "vex.v", password = "first-password" });
        var hacker = device with
        {
            Cookies = $"{device.Cookies}; hacking-session={BreachTestData.CookieOf(access, "hacking-session")}"
        };
        await CreateCredentialsAsync(character, "second-password");

        Assert.Equal(Closed, await _data.RefusalAsync(hacker, HttpMethod.Get, BreachTestData.SessionPath));
    }

    [Fact]
    public async Task DisabledNetworkEndsTheSession()
    {
        await _data.DisableAsync(_network);

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task DeviceThatLosesTheNetworkEndsTheSession()
    {
        await TakeNetworkFromDeviceAsync();

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task SessionEndedForALostNetworkStaysEndedWhenTheNetworkIsBack()
    {
        await _data.DisableAsync(_network);
        await SessionRefusalAsync();
        await factory.Services.GetRequiredService<INetworkService>()
            .EnableNetworkAsync(_network.NetworkId, TestContext.Current.CancellationToken);

        Assert.Equal(Closed, await SessionRefusalAsync());
    }

    [Fact]
    public async Task EndedSessionCannotStartAChallenge()
    {
        await _data.LeaveAsync(_hacker);

        using var response = await _data.Challenges.StartAsync(_hacker, _network.NetworkId, target: "network");

        Assert.Equal(Closed, await ErrorAsync(response));
    }

    [Fact]
    public async Task ChallengeRunningWhenTheHackerLeavesFailsWithItsCooldown()
    {
        await _data.Challenges.SaveSettingsAsync(HackingSettings.Default with { DurationBaseSeconds = 600 });
        await _data.Challenges.StartedAsync(_hacker, _network.NetworkId, target: "network");
        await _data.LeaveAsync(_hacker);
        var again = await _data.IdentifiedAsync(_hacker, _network);

        using var response = await _data.Challenges.StartAsync(again, _network.NetworkId, target: "network");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.challengeCooldown"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionBelongsToItsDevice()
    {
        var other = await _data.AtDeviceAsync(_hacker, _network);
        var stolen = other with { Cookies = $"{other.Cookies};{_hacker.Cookies.Split(';')[1]}" };

        Assert.Equal(Closed, await _data.RefusalAsync(stolen, HttpMethod.Get, BreachTestData.SessionPath));
    }

    private async Task FailAsync(SignedInCharacter hacker) =>
        (await _data.Challenges.GiveUpAsync(hacker,
            await _data.Challenges.StartedAsync(hacker, _network.NetworkId, target: "network"))).Dispose();

    private Task<HttpStatusCode> SessionStatusAsync() => _data.StatusAsync(_hacker, BreachTestData.SessionPath);

    private Task<ErrorSnapshot> SessionRefusalAsync() =>
        _data.RefusalAsync(_hacker, HttpMethod.Get, BreachTestData.SessionPath);

    private Task<ErrorSnapshot> BreachRefusalAsync() =>
        _data.RefusalAsync(_hacker, HttpMethod.Get, BreachTestData.BreachPath);

    private IEnumerable<string> EndsLogged(string ending) =>
        factory.LogMessages.Messages.Where(message =>
            message.StartsWith("Ended hacking session ", StringComparison.Ordinal)
            && message.Contains($"of character {_hacker.Summary.CharacterId:D}", StringComparison.Ordinal)
            && message.EndsWith(ending, StringComparison.Ordinal));

    private async Task TakeNetworkFromDeviceAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var device = (await factory.Services.GetRequiredService<IDeviceListService>().GetDevicesAsync(token))
            .Single(device => device.NetworkIds.SequenceEqual([_network.NetworkId]));
        await factory.Services.GetRequiredService<IDeviceRegistrationService>()
            .ChangeNetworksAsync(device.DeviceId, device.Version, [_data.Characters.NetworkId], token);
    }

    private async Task CreateCredentialsAsync(SignedInCharacter character, string password)
    {
        var networkId = _data.Characters.NetworkId;
        var device = character with
        {
            Cookies = await _data.Characters.DeviceAsync($"Home {Guid.NewGuid():N}", networkId)
        };
        using var response = await _data.SendAsync(device, HttpMethod.Post, $"{DevicePath}/networks/{networkId:D}/credentials",
            new { accessCode = character.CardCode, userName = "vex.v", password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
