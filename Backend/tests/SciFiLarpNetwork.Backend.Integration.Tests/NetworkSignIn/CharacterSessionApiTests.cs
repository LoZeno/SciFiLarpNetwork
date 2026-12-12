using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>Signing in through the API, the character-session cookie, and ending sessions (SPEC-43).</summary>
[Collection("Backend database integration")]
public sealed class CharacterSessionApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SessionPath = "/local/api/v1/device/character-session";
    private const string SessionCookiePrefix = "character-session=";

    private readonly NetworkSignInTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task NetworkResourceOffersSignInWithAnAccessCode()
    {
        var setup = await SetUpAsync();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, NetworkPath(setup.Network), null, setup.Secret);
        var action = (await ReadAsync(response)).Root.GetProperty("actions")[0];

        Assert.Equal(
            $"sign-in:POST:{NetworkPath(setup.Network)}/sign-in:accessCode",
            $"{action.GetProperty("name").GetString()}:{action.GetProperty("method").GetString()}:" +
            $"{action.GetProperty("href").GetString()}:" +
            string.Join(',', action.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("name").GetString())));
    }

    [Fact]
    public async Task NetworkResourceOffersEndingTheDeviceCharacterSessions()
    {
        var setup = await SetUpAsync();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, NetworkPath(setup.Network), null, setup.Secret);
        var action = (await ReadAsync(response)).Root.GetProperty("actions")[1];

        Assert.Equal(
            $"end-character-session:DELETE:{SessionPath}",
            $"{action.GetProperty("name").GetString()}:{action.GetProperty("method").GetString()}:" +
            action.GetProperty("href").GetString());
    }

    [Fact]
    public async Task DeviceResourceLinksTheCharacterSession()
    {
        var setup = await SetUpAsync();

        using var response = await SendAsync(setup.Client, HttpMethod.Get, DevicePath, null, setup.Secret);

        Assert.Equal(SessionPath, (await ReadAsync(response)).LinkHref(SirenRelations.CharacterSession));
    }

    [Fact]
    public async Task SigningInReturnsTheCharacterAndTheNetwork()
    {
        var setup = await SetUpAsync();

        using var response = await SignInAsync(setup, setup.Code);
        var document = await ReadAsync(response);

        Assert.Equal((HttpStatusCode.Created, "Kira", "public"),
            (response.StatusCode, document.Property("name").GetString(), document.Property("networkCode").GetString()));
    }

    [Fact]
    public async Task SigningInSetsAProtectedCookieThatEndsWithTheGameDay()
    {
        var setup = await SetUpAsync();
        var endsAt = new DateTimeOffset(NetworkSignInTestData.On(1, 6),
            TimeZoneInfo.Local.GetUtcOffset(NetworkSignInTestData.On(1, 6)));

        using var response = await SignInAsync(setup, setup.Code);

        Assert.Equal(
            $"expires={endsAt.UtcDateTime.ToString("R", CultureInfo.InvariantCulture)}; path=/local/api; secure; samesite=strict; httponly",
            SessionCookieAttributes(response));
    }

    [Fact]
    public async Task SignInResponseBodyHoldsNeitherTheCodeNorTheToken()
    {
        var setup = await SetUpAsync();

        using var response = await SignInAsync(setup, setup.Code);
        var body = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal((false, false),
            (body.Contains(setup.Code, StringComparison.OrdinalIgnoreCase),
                body.Contains(SessionTokenOf(response)!, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task UnknownCodeIsRefusedAsNotRecognised()
    {
        var setup = await SetUpAsync();

        using var response = await SignInAsync(setup, "ABCD-EFGH-JKMN");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.signInNotRecognised"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RetiredCharacterIsRefusedAsNotActive()
    {
        var setup = await SetUpAsync();
        await data.ChangeAsync(setup.Character.Character, definition => definition with { Status = CharacterStatus.Retired });

        using var response = await SignInAsync(setup, setup.Code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNotActive"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterNotRegisteredTodayIsRefused()
    {
        var setup = await SetUpAsync(dayIndexes: 1);

        using var response = await SignInAsync(setup, setup.Code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNotRegisteredToday"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterWithoutTheNetworkIsRefused()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");

        using var response = await SignInAsync(setup, setup.Code, setup.ExtraNetwork);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.signInNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceCannotSignIn()
    {
        var setup = await SetUpAsync();

        using var response = await SendAsync(setup.Client, HttpMethod.Post, $"{NetworkPath(setup.Network)}/sign-in", null,
            payload: new { accessCode = setup.Code });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkNotOnTheDeviceIsRefusedEvenForACharacterThatHasIt()
    {
        var setup = await SetUpAsync();
        var group = await data.NetworkAsync("group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [group] });

        using var response = await SignInAsync(setup, setup.Code, group);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusedSignInClearsTheSessionCookie()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);

        using var response = await SignInAsync(setup, "ABCD-EFGH-JKMN", sessionToken: token);

        Assert.StartsWith("expires=Thu, 01 Jan 1970", SessionCookieAttributes(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignedInDeviceReadsItsSession()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal("Kira", (await ReadAsync(response)).Property("name").GetString());
    }

    [Fact]
    public async Task EndedSessionIsReportedAsEnded()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        using (await SendWithCookiesAsync(setup.Client, HttpMethod.Delete, SessionPath, setup.Secret, token))
        {
        }

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EndingSessionsWithoutOneSucceeds()
    {
        var setup = await SetUpAsync();

        using var response = await SendWithCookiesAsync(setup.Client, HttpMethod.Delete, SessionPath, setup.Secret, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task SessionEndsWithItsGameDay()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        data.SetLocalNow(NetworkSignInTestData.On(1, 6));

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionTokenDoesNotWorkFromAnotherDevice()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        var otherSecret = await RegisterAsync(setup.Client, setup.AdministratorToken, "Second terminal", setup.Network);

        using var response = await SendWithCookiesAsync(setup.Client, HttpMethod.Get, SessionPath, otherSecret, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionEndsWhenItsNetworkIsDisabled()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [setup.ExtraNetwork] });
        using (var signIn = await SignInAsync(setup, setup.Code, setup.ExtraNetwork))
        {
            var token = SessionTokenOf(signIn);
            await factory.Services.GetRequiredService<INetworkService>().DisableNetworkAsync(setup.ExtraNetwork, Token);

            using var response = await GetSessionAsync(setup, token);

            Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
        }
    }

    [Fact]
    public async Task SessionEndsWhenItsCharacterIsRetired()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.ChangeAsync(setup.Character.Character, definition => definition with { Status = CharacterStatus.Retired });

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionEndsWhenItsPlayerIsDeactivated()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await factory.Services.GetRequiredService<IPlayerService>()
            .DeactivatePlayerAsync(setup.Character.Character.PlayerId, Token);

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionEndsWhenItsCharacterIsUnregisteredFromTheGameDay()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.UnregisterAsync(setup.Character, dayIndex: 0);

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionEndsWhenItsCharacterLosesTheNetwork()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [setup.ExtraNetwork] });
        string? token;
        using (var signIn = await SignInAsync(setup, setup.Code, setup.ExtraNetwork))
        {
            token = SessionTokenOf(signIn);
        }

        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [] });

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SessionEndsWhenItsAccessCardIsPrintedAgain()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.Cards.PrintCodeAsync(setup.Character.Event, setup.Character.Character);

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusedSessionStaysEndedWhenItsCharacterIsActiveAgain()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.ChangeAsync(setup.Character.Character, definition => definition with { Status = CharacterStatus.Retired });
        (await GetSessionAsync(setup, token)).Dispose();
        await data.ChangeAsync(setup.Character.Character, definition => definition with { Status = CharacterStatus.Active });

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusedSessionStaysEndedWhenItsNetworkIsEnabledAgain()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [setup.ExtraNetwork] });
        string? token;
        using (var signIn = await SignInAsync(setup, setup.Code, setup.ExtraNetwork))
        {
            token = SessionTokenOf(signIn);
        }

        var networks = factory.Services.GetRequiredService<INetworkService>();
        await networks.DisableNetworkAsync(setup.ExtraNetwork, Token);
        (await GetSessionAsync(setup, token)).Dispose();
        await networks.EnableNetworkAsync(setup.ExtraNetwork, Token);

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SigningOutRecordsWhyTheSessionEnded()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);

        (await SendWithCookiesAsync(setup.Client, HttpMethod.Delete, SessionPath, setup.Secret, token)).Dispose();

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.SignedOut, null)], await SessionEndsAsync());
    }

    [Fact]
    public async Task SigningInAgainRecordsWhyTheSessionEnded()
    {
        var setup = await SetUpAsync();
        await SignedInTokenAsync(setup);

        await SignedInTokenAsync(setup);

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.SignInAttempt, null)], await SessionEndsAsync());
    }

    [Fact]
    public async Task ExpiredSessionRecordsWhyItEnded()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        data.SetLocalNow(NetworkSignInTestData.On(1, 6));

        (await GetSessionAsync(setup, token)).Dispose();

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.Expired, null)], await SessionEndsAsync());
    }

    [Fact]
    public async Task SessionOfARetiredCharacterRecordsTheRefusal()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.ChangeAsync(setup.Character.Character, definition => definition with { Status = CharacterStatus.Retired });

        (await GetSessionAsync(setup, token)).Dispose();

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.Refused, SignInRefusal.NotActive)], await SessionEndsAsync());
    }

    [Fact]
    public async Task SessionOfAPrintedAgainCardRecordsWhyItEnded()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.Cards.PrintCodeAsync(setup.Character.Event, setup.Character.Character);

        (await GetSessionAsync(setup, token)).Dispose();

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.CardPrintedAgain, null)], await SessionEndsAsync());
    }

    [Fact]
    public async Task SessionOnAClosedNetworkRecordsWhyItEnded()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [setup.ExtraNetwork] });
        string? token;
        using (var signIn = await SignInAsync(setup, setup.Code, setup.ExtraNetwork))
        {
            token = SessionTokenOf(signIn);
        }

        await factory.Services.GetRequiredService<INetworkService>().DisableNetworkAsync(setup.ExtraNetwork, Token);

        (await GetSessionAsync(setup, token)).Dispose();

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.NetworkClosed, null)], await SessionEndsAsync());
    }

    [Fact]
    public async Task UnregisteringTheDeviceEndsItsSession()
    {
        var setup = await SetUpAsync();
        await SignedInTokenAsync(setup);
        var deviceId = (await factory.Services.GetRequiredService<IDeviceAccessService>().FindDeviceAsync(setup.Secret, Token))!.DeviceId;

        await factory.Services.GetRequiredService<IDeviceRegistrationService>().UnregisterAsync(deviceId, Token);

        Assert.Equal([new SessionEnd(CharacterSessionEndReason.DeviceUnregistered, null)], await SessionEndsAsync());
    }

    [Fact]
    public async Task UnregisteringThroughManagementAttributesTheEndToTheAdministrator()
    {
        var setup = await SetUpAsync();
        await SignedInTokenAsync(setup);
        var deviceId = (await factory.Services.GetRequiredService<IDeviceAccessService>().FindDeviceAsync(setup.Secret, Token))!.DeviceId;

        (await SendAsync(setup.Client, HttpMethod.Delete, $"/local/api/v1/devices/{deviceId:D}", setup.AdministratorToken)).Dispose();

        Assert.Equal([(await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D")], await SessionEndActorsAsync());
    }

    [Fact]
    public async Task SigningOutAttributesTheEndToTheCharacter()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);

        (await SendWithCookiesAsync(setup.Client, HttpMethod.Delete, SessionPath, setup.Secret, token)).Dispose();

        Assert.Equal([setup.Character.Character.CharacterId.ToString("D")], await SessionEndActorsAsync());
    }

    [Fact]
    public async Task SessionEndedByParallelRequestsIsLoggedOnce()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.Cards.PrintCodeAsync(setup.Character.Event, setup.Character.Character);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => GetSessionAsync(setup, token)));
        foreach (var response in responses)
        {
            response.Dispose();
        }

        Assert.Single(factory.LogMessages.Messages, message =>
            message.Contains($"of character {setup.Character.Character.CharacterId:D}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SessionEndedByTheServerIsLogged()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.Cards.PrintCodeAsync(setup.Character.Event, setup.Character.Character);

        (await GetSessionAsync(setup, token)).Dispose();

        Assert.Contains(factory.LogMessages.Messages, message => message.StartsWith(
            "Ended character session ", StringComparison.Ordinal) && message.Contains(
            $"of character {setup.Character.Character.CharacterId:D}", StringComparison.Ordinal) && message.EndsWith(
            ": CardPrintedAgain.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CharacterActionIsRefusedWhenTheCharacterIsRetired()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await data.ChangeAsync(setup.Character.Character, definition => definition with { Status = CharacterStatus.Retired });
        await using var probeHost = ProbeHost();

        using var response = await SendWithCookiesAsync(probeHost.CreateClient(), HttpMethod.Post, CharacterActionPath,
            setup.Secret, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterActionReceivesTheSignedInCharacter()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        await using var probeHost = ProbeHost();

        using var response = await SendWithCookiesAsync(probeHost.CreateClient(), HttpMethod.Post, CharacterActionPath,
            setup.Secret, token);

        Assert.Equal("Kira", (await ReadAsync(response)).Property("name").GetString());
    }

    [Fact]
    public async Task CharacterActionIsRefusedWhenTheSessionNetworkIsDisabled()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [setup.ExtraNetwork] });
        string? token;
        using (var signIn = await SignInAsync(setup, setup.Code, setup.ExtraNetwork))
        {
            token = SessionTokenOf(signIn);
        }

        await factory.Services.GetRequiredService<INetworkService>().DisableNetworkAsync(setup.ExtraNetwork, Token);
        await using var probeHost = ProbeHost();

        using var response = await SendWithCookiesAsync(probeHost.CreateClient(), HttpMethod.Post, CharacterActionPath,
            setup.Secret, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterActionIsRefusedWhenTheSessionNetworkLeavesTheDevice()
    {
        var setup = await SetUpAsync(extraDeviceNetwork: "group");
        await data.ChangeAsync(setup.Character.Character, definition => definition with { NetworkIds = [setup.ExtraNetwork] });
        string? token;
        using (var signIn = await SignInAsync(setup, setup.Code, setup.ExtraNetwork))
        {
            token = SessionTokenOf(signIn);
        }

        var devices = factory.Services.GetRequiredService<IDeviceAccessService>();
        var device = (await devices.FindDeviceAsync(setup.Secret, Token))!;
        await factory.Services.GetRequiredService<IDeviceRegistrationService>()
            .ChangeNetworksAsync(device.DeviceId, device.Version, [setup.Network], Token);
        await using var probeHost = ProbeHost();

        using var response = await SendWithCookiesAsync(probeHost.CreateClient(), HttpMethod.Post, CharacterActionPath,
            setup.Secret, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceCannotReadASession()
    {
        var setup = await SetUpAsync();
        var token = await SignedInTokenAsync(setup);
        var deviceId = (await factory.Services.GetRequiredService<IDeviceAccessService>().FindDeviceAsync(setup.Secret, Token))!.DeviceId;
        await factory.Services.GetRequiredService<IDeviceRegistrationService>().UnregisterAsync(deviceId, Token);

        using var response = await GetSessionAsync(setup, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SignInOverTheLimitIsRefused()
    {
        var setup = await SetUpAsync();
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("NetworkSignIn:RateLimit:PermitLimit", "1"));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using (await SignInAsync(setup with { Client = client }, "ABCD-EFGH-JKMN"))
        {
        }

        using var response = await SignInAsync(setup with { Client = client }, setup.Code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManySignInAttempts"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SignInLimitCountsEachDeviceOnItsOwn()
    {
        var setup = await SetUpAsync();
        var otherSecret = await RegisterAsync(setup.Client, setup.AdministratorToken, "Second terminal", setup.Network);
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("NetworkSignIn:RateLimit:PermitLimit", "1"));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using (await SignInAsync(setup with { Client = client }, "ABCD-EFGH-JKMN"))
        {
        }

        using var response = await SignInAsync(setup with { Client = client, Secret = otherSecret }, setup.Code);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task EachDeviceOverTheSignInLimitIsLoggedByName()
    {
        var setup = await SetUpAsync();
        var otherSecret = await RegisterAsync(setup.Client, setup.AdministratorToken, "Second terminal", setup.Network);
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("NetworkSignIn:RateLimit:PermitLimit", "1"));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        foreach (var secret in new[] { setup.Secret, setup.Secret, otherSecret, otherSecret })
        {
            (await SignInAsync(setup with { Client = client, Secret = secret }, "ABCD-EFGH-JKMN")).Dispose();
        }

        Assert.Contains(
            $"Too many network sign-in attempts from device \"Second terminal\" at 127.0.0.1 on {NetworkPath(setup.Network)}/sign-in; refusing them for up to 60 seconds.",
            factory.LogMessages.Messages);
    }

    [Fact]
    public async Task RefusedSignInsLookUpTheDeviceOnlyForTheWarning()
    {
        var setup = await SetUpAsync();
        var lookups = new CountingDeviceAccess();
        await using var limited = factory.WithWebHostBuilder(builder => builder
            .UseSetting("NetworkSignIn:RateLimit:PermitLimit", "1")
            .ConfigureTestServices(services => lookups.Decorate(services)));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var limitedSetup = setup with { Client = client };
        (await SignInAsync(limitedSetup, "ABCD-EFGH-JKMN")).Dispose();
        (await SignInAsync(limitedSetup, "ABCD-EFGH-JKMN")).Dispose();
        var afterFirstRefusal = lookups.Finds;

        for (var attempt = 0; attempt < 10; attempt++)
        {
            (await SignInAsync(limitedSetup, "ABCD-EFGH-JKMN")).Dispose();
        }

        Assert.Equal(afterFirstRefusal, lookups.Finds);
    }

    [Fact]
    public async Task ForgettingExpiredWarningsKeepsTheOthers()
    {
        var setup = await SetUpAsync();
        var start = NetworkSignInTestData.On(0, 12);
        var secrets = new Dictionary<string, string>
        {
            ["A"] = setup.Secret,
            ["B"] = await RegisterAsync(setup.Client, setup.AdministratorToken, "Warned terminal B", setup.Network),
            ["C"] = await RegisterAsync(setup.Client, setup.AdministratorToken, "Warned terminal C", setup.Network)
        };
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("NetworkSignIn:RateLimit:PermitLimit", "1"));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        async Task RefuseAsync(string device, int attempts)
        {
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                (await SignInAsync(setup with { Client = client, Secret = secrets[device] }, "ABCD-EFGH-JKMN")).Dispose();
            }
        }

        await RefuseAsync("A", 2);
        data.SetLocalNow(start.AddSeconds(30));
        await RefuseAsync("B", 2);
        data.SetLocalNow(start.AddSeconds(70));
        await RefuseAsync("C", 2);

        await RefuseAsync("B", 1);

        Assert.Single(factory.LogMessages.Messages, message =>
            message.Contains("device \"Warned terminal B\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InvalidGameDayEndHourStopsTheServer()
    {
        await using var misconfigured = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Events:GameDayEndsAt", "25:00"));

        var exception = Record.Exception(() => misconfigured.CreateClient());

        Assert.Contains("Events:GameDayEndsAt", exception?.ToString(), StringComparison.Ordinal);
    }

    private async Task<Setup> SetUpAsync(string? extraDeviceNetwork = null, params int[] dayIndexes)
    {
        var client = CreateClient(factory);
        var administratorToken = await AdministratorTokenAsync(factory, client);
        var network = await data.DefaultNetworkAsync();
        var extra = extraDeviceNetwork is null ? Guid.Empty : await data.NetworkAsync(extraDeviceNetwork);
        var secret = extraDeviceNetwork is null
            ? await RegisterAsync(client, administratorToken, "Lab terminal", network)
            : await RegisterAsync(client, administratorToken, "Lab terminal", network, extra);
        var character = await data.SignedUpAsync("Kira", dayIndexes);
        return new Setup(client, administratorToken, secret, network, extra, character, character.Code);
    }

    private static string NetworkPath(Guid networkId) => $"{DevicePath}/networks/{networkId:D}";

    private const string CharacterActionPath = "/local/api/v1/contract-test/character-action";

    /// <summary>The server with <see cref="CharacterSessionProbeController"/>, a character action guarded by the session check.</summary>
    private WebApplicationFactory<Program> ProbeHost() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddControllers().PartManager.ApplicationParts.Add(
                new AssemblyPart(typeof(CharacterSessionProbeController).Assembly))));

    private static Task<HttpResponseMessage> SignInAsync(Setup setup, string code, Guid? networkId = null,
        string? sessionToken = null) =>
        SendWithCookiesAsync(setup.Client, HttpMethod.Post, $"{NetworkPath(networkId ?? setup.Network)}/sign-in",
            setup.Secret, sessionToken, new { accessCode = code });

    private async Task<SessionEnd[]> SessionEndsAsync()
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return [.. (await query.Events.QueryRawEventDataOnly<CharacterSessionEnded>().ToListAsync(Token))
            .Select(ended => new SessionEnd(ended.Reason, ended.Refusal))];
    }

    private async Task<string?[]> SessionEndActorsAsync()
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return [.. (await query.Events.QueryAllRawEvents().ToListAsync(Token))
            .Where(item => item.Data is CharacterSessionEnded)
            .Select(item => item.UserName)];
    }

    private static Task<HttpResponseMessage> GetSessionAsync(Setup setup, string? token) =>
        SendWithCookiesAsync(setup.Client, HttpMethod.Get, SessionPath, setup.Secret, token);

    private static async Task<string> SignedInTokenAsync(Setup setup)
    {
        using var response = await SignInAsync(setup, setup.Code);
        return SessionTokenOf(response)!;
    }

    private static async Task<HttpResponseMessage> SendWithCookiesAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? deviceSecret,
        string? sessionToken,
        object? payload = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Accept.ParseAdd(SirenMediaTypes.Json);
        var cookies = new[]
            {
                deviceSecret is null ? null : $"device={deviceSecret}",
                sessionToken is null ? null : $"{SessionCookiePrefix}{sessionToken}"
            }
            .OfType<string>()
            .ToArray();
        if (cookies.Length > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", cookies));
        }

        if (payload is not null)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, Token);
    }

    private static string? SessionSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(value => value.StartsWith(SessionCookiePrefix, StringComparison.Ordinal))
            : null;

    private static string? SessionTokenOf(HttpResponseMessage response) =>
        SessionSetCookie(response)?.Split(';')[0][SessionCookiePrefix.Length..];

    private static string? SessionCookieAttributes(HttpResponseMessage response) =>
        SessionSetCookie(response) is { } cookie ? string.Join(';', cookie.Split(';').Skip(1)).Trim() : null;

    /// <summary>Counts device lookups made through <see cref="IDeviceAccessService"/>.</summary>
    private sealed class CountingDeviceAccess
    {
        private int finds;

        public int Finds => Volatile.Read(ref finds);

        public void Decorate(IServiceCollection services)
        {
            var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IDeviceAccessService));
            services.Remove(registered);
            services.AddSingleton<IDeviceAccessService>(provider => new Counter(
                (IDeviceAccessService)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!), this));
        }

        private sealed class Counter(IDeviceAccessService inner, CountingDeviceAccess counts) : IDeviceAccessService
        {
            public Task<DeviceSummary?> FindDeviceAsync(string? secret, CancellationToken cancellationToken = default)
            {
                Interlocked.Increment(ref counts.finds);
                return inner.FindDeviceAsync(secret, cancellationToken);
            }

            public Task<DeviceNetworkAccess> OpenNetworkAsync(
                string? secret,
                Guid networkId,
                CancellationToken cancellationToken = default) =>
                inner.OpenNetworkAsync(secret, networkId, cancellationToken);
        }
    }

    private sealed record SessionEnd(CharacterSessionEndReason Reason, SignInRefusal? Refusal);

    private sealed record Setup(
        HttpClient Client,
        string AdministratorToken,
        string Secret,
        Guid Network,
        Guid ExtraNetwork,
        SignedUpCharacter Character,
        string Code);
}
