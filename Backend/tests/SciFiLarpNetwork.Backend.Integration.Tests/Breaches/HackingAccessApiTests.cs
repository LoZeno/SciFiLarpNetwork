using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Who the hacking access of a network lets in (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class HackingAccessApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachTestData _data = new(factory);
    private readonly NetworkSignInTestData _signIn = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task NetworkResourceOffersTheHackingAccess()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        using var response = await _data.SendAsync(hacker, HttpMethod.Get, $"{DevicePath}/networks/{network.NetworkId:D}");

        Assert.Contains("hacking-access", (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task NetworkResourceLinksTheHackingSessionSoAReloadedPageFindsIt()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        using var response = await _data.SendAsync(hacker, HttpMethod.Get, $"{DevicePath}/networks/{network.NetworkId:D}");

        Assert.Equal(BreachTestData.SessionPath, (await ReadAsync(response)).LinkHref(SirenRelations.HackingSession));
    }

    [Fact]
    public async Task AccessCardOpensTheHackingAccessOfANetworkTheCharacterDoesNotHave()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        using var response = await _data.AccessWithCardAsync(hacker, network.NetworkId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task SameAccessCardIsRefusedBySignInThere()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNetworkNotAllowed"),
            await _data.RefusalAsync(hacker, HttpMethod.Post, $"{DevicePath}/networks/{network.NetworkId:D}/sign-in",
                new { accessCode = hacker.CardCode }));
    }

    [Fact]
    public async Task UserNameIsRefusedOnANetworkTheCharacterDoesNotHave()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();
        await CreateCredentialsAsync(hacker);

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNetworkNotAllowed"), false),
            await RefusedAsync(hacker, network, new { userName = "kira.v", password = "correct-horse" }));
    }

    [Fact]
    public async Task UserNameOpensTheHackingAccessOfANetworkTheCharacterHas()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();
        await CreateCredentialsAsync(hacker);
        await _signIn.ChangeAsync(hacker.Summary, definition => definition with { NetworkIds = [network.NetworkId] });

        using var response = await _data.AccessAsync(hacker, network.NetworkId,
            new { userName = "kira.v", password = "correct-horse" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task DeviceWithoutTheNetworkIsRefusedBeforeTheCardIsLookedUp()
    {
        var (hacker, _) = await AtEnemyDeviceAsync();
        var other = await _data.NetworkAsync(code: "other");

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), false),
            await RefusedAsync(hacker, other, new { accessCode = "ABCD-EFGH-JKMN" }));
    }

    [Fact]
    public async Task UnknownAccessCodeIsNotRecognised()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.signInNotRecognised"), false),
            await RefusedAsync(hacker, network, new { accessCode = "ABCD-EFGH-JKMN" }));
    }

    [Fact]
    public async Task UnknownUserNameIsNotRecognised()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.signInPasswordNotRecognised"), false),
            await RefusedAsync(hacker, network, new { userName = "nobody", password = "correct-horse" }));
    }

    [Fact]
    public async Task RetiredCharacterIsRefusedBeforeItsRegistrationIsChecked()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();
        await UnregisterAsync(hacker);
        await _signIn.ChangeAsync(hacker.Summary, definition => definition with { Status = CharacterStatus.Retired });

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNotActive"), false),
            await RefusedAsync(hacker, network, new { accessCode = hacker.CardCode }));
    }

    [Fact]
    public async Task CharacterNotRegisteredTodayIsRefusedBeforeItsSkillsAreChecked()
    {
        var character = await _data.Characters.SignedInAsync(inbox: null);
        var network = await _data.NetworkAsync();
        await UnregisterAsync(character);

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNotRegisteredToday"), false),
            await RefusedAsync(await _data.AtDeviceAsync(character, network), network,
                new { accessCode = character.CardCode }));
    }

    [Fact]
    public async Task UserNameOfACharacterThatCannotHackIsFirstRefusedForTheNetwork()
    {
        var character = await _data.Characters.SignedInAsync(inbox: null);
        await CreateCredentialsAsync(character);
        var network = await _data.NetworkAsync();

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNetworkNotAllowed"), false),
            await RefusedAsync(await _data.AtDeviceAsync(character, network), network,
                new { userName = "kira.v", password = "correct-horse" }));
    }

    [Fact]
    public async Task CharacterThatCannotHackIsRefused()
    {
        var character = await _data.Characters.SignedInAsync(inbox: null);
        var network = await _data.NetworkAsync();

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.hackingNotAllowed"), false),
            await RefusedAsync(await _data.AtDeviceAsync(character, network), network,
                new { accessCode = character.CardCode }));
    }

    [Fact]
    public async Task RefusalEndsTheHackingSessionThatWasOnTheDevice()
    {
        var network = await _data.NetworkAsync();
        var hacker = await _data.HackingAsync(await _data.Challenges.HackerAsync(), network);
        await RefusedAsync(hacker, network, new { accessCode = "ABCD-EFGH-JKMN" });

        Assert.Equal(HttpStatusCode.Unauthorized, await _data.StatusAsync(hacker, BreachTestData.SessionPath));
    }

    [Fact]
    public async Task AttemptsShareTheLimitOfSignInAttempts()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();
        factory.LimitTo("NetworkSignIn:RateLimit", 1);
        await _data.RefusalAsync(hacker, HttpMethod.Post, $"{DevicePath}/networks/{network.NetworkId:D}/sign-in",
            new { accessCode = "ABCD-EFGH-JKMN" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManySignInAttempts"),
            await _data.RefusalAsync(hacker, HttpMethod.Post, $"{DevicePath}/networks/{network.NetworkId:D}/hacking-access",
                new { accessCode = hacker.CardCode }));
    }

    [Fact]
    public async Task HackingSessionSaysNothingAboutTheHacker()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        using var response = await _data.AccessWithCardAsync(hacker, network.NetworkId);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal((false, false),
            (body.Contains("Kira", StringComparison.OrdinalIgnoreCase),
                body.Contains(hacker.Summary.CharacterId.ToString("D"), StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task HackingSessionLinksTheChallengesButNotYetTheBreach()
    {
        var (hacker, network) = await AtEnemyDeviceAsync();

        using var response = await _data.AccessWithCardAsync(hacker, network.NetworkId);
        var session = await ReadAsync(response);

        Assert.Equal((false, $"{DevicePath}/hacking-challenges", null),
            (session.Property("isBreached").GetBoolean(), session.LinkHref(SirenRelations.HackingChallenges),
                session.LinkHref(SirenRelations.Breach)));
    }

    private async Task<(SignedInCharacter Hacker, NetworkSummary Network)> AtEnemyDeviceAsync()
    {
        var hacker = await _data.Challenges.HackerAsync();
        var network = await _data.NetworkAsync();
        return (await _data.AtDeviceAsync(hacker, network), network);
    }

    /// <returns>The refusal, and whether it left a hacking session cookie.</returns>
    private async Task<(ErrorSnapshot Refusal, bool HasSession)> RefusedAsync(SignedInCharacter hacker, NetworkSummary network,
        object proof)
    {
        using var response = await _data.AccessAsync(hacker, network.NetworkId, proof);
        return (await ErrorAsync(response), BreachTestData.CookieOf(response, "hacking-session") is { Length: > 0 });
    }


    /// <summary>Creates credentials on the character's own network, from another device.</summary>
    private async Task CreateCredentialsAsync(SignedInCharacter character)
    {
        var networkId = _data.Characters.NetworkId;
        var device = character with { Cookies = await _data.Characters.DeviceAsync("Home terminal", networkId) };
        using var response = await _data.SendAsync(device, HttpMethod.Post,
            $"{DevicePath}/networks/{networkId:D}/credentials",
            new { accessCode = character.CardCode, userName = "kira.v", password = "correct-horse" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private Task UnregisterAsync(SignedInCharacter character) =>
        _signIn.UnregisterAsync(new SignedUpCharacter(character.Event!, character.Summary, character.CardCode!), dayIndex: 0);
}
