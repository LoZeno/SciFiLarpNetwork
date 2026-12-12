using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>Who may sign in, sessions and their end, through the public sign-in and session services (SPEC-43).</summary>
[Collection("Backend database integration")]
public sealed class NetworkSignInServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly NetworkSignInTestData data = new(factory);
    private readonly Guid device = Guid.NewGuid();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RegisteredActiveCharacterSignsInToTheDefaultNetwork()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(signedUp.Character.CharacterId, result.Session?.CharacterId);
    }

    [Fact]
    public async Task CodeIsAcceptedInLowerCaseWithoutHyphens()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();

        var result = await data.SignInAsync(device, network, signedUp.Code.Replace("-", "").ToLowerInvariant());

        Assert.Null(result.Refusal);
    }

    [Fact]
    public async Task UnknownCodeIsNotRecognised()
    {
        var network = await data.DefaultNetworkAsync();
        await data.SignedUpAsync();

        var result = await data.SignInAsync(device, network, "ABCD-EFGH-JKMN");

        Assert.Equal(SignInRefusal.NotRecognised, result.Refusal);
    }

    [Fact]
    public async Task ReplacedCodeIsNotRecognised()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        await data.Cards.PrintCodeAsync(signedUp.Event, signedUp.Character);

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NotRecognised, result.Refusal);
    }

    [Fact]
    public async Task CodeOfAnEventWithoutAGameDayTodayIsNotRecognised()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        data.SetLocalNow(NetworkSignInTestData.On(10, 12));

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NotRecognised, result.Refusal);
    }

    [Fact]
    public async Task CharacterNotRegisteredForTodayIsRefused()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync("Kira", 1);

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NotRegisteredToday, result.Refusal);
    }

    [Fact]
    public async Task CharacterRegisteredForTodaySignsInAfterMidnightBeforeTheEndHour()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync("Kira", 0);
        data.SetLocalNow(NetworkSignInTestData.On(1, 5, 59));

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Null(result.Refusal);
    }

    [Fact]
    public async Task CharacterRegisteredForYesterdayIsRefusedFromTheEndHour()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync("Kira", 0);
        data.SetLocalNow(NetworkSignInTestData.On(1, 6));

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NotRegisteredToday, result.Refusal);
    }

    [Fact]
    public async Task RetiredCharacterIsRefused()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        await data.ChangeAsync(signedUp.Character, definition => definition with { Status = CharacterStatus.Retired });

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NotActive, result.Refusal);
    }

    [Fact]
    public async Task CharacterOfAnInactivePlayerIsRefused()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        await factory.Services.GetRequiredService<IPlayerService>()
            .DeactivatePlayerAsync(signedUp.Character.PlayerId, Token);

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NotActive, result.Refusal);
    }

    [Fact]
    public async Task CharacterWithoutAGroupNetworkIsRefusedOnIt()
    {
        await data.DefaultNetworkAsync();
        var group = await data.NetworkAsync("group");
        var signedUp = await data.SignedUpAsync();

        var result = await data.SignInAsync(device, group, signedUp.Code);

        Assert.Equal(SignInRefusal.NetworkNotAllowed, result.Refusal);
    }

    [Fact]
    public async Task CharacterWithAGroupNetworkSignsInToIt()
    {
        await data.DefaultNetworkAsync();
        var group = await data.NetworkAsync("group");
        var signedUp = await data.SignedUpAsync();
        await data.ChangeAsync(signedUp.Character, definition => definition with { NetworkIds = [group] });

        var result = await data.SignInAsync(device, group, signedUp.Code);

        Assert.Null(result.Refusal);
    }

    [Fact]
    public async Task NpcWithoutTheDefaultNetworkIsRefusedOnIt()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        await data.ChangeAsync(signedUp.Character,
            definition => definition with { Kind = CharacterKind.Npc, HasDefaultNetwork = false });

        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(SignInRefusal.NetworkNotAllowed, result.Refusal);
    }

    [Fact]
    public async Task SessionEndsWhenItsGameDayEnds()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Equal(
            new DateTimeOffset(NetworkSignInTestData.On(1, 6), TimeZoneInfo.Local.GetUtcOffset(NetworkSignInTestData.On(1, 6))),
            result.Session!.ExpiresAtUtc);
    }

    [Fact]
    public async Task SessionIsFoundByItsTokenOnItsDevice()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);

        var session = await data.Sessions.FindAsync(result.Token, device, Token);

        Assert.Equal(result.Session, session);
    }

    [Fact]
    public async Task SessionIsNotFoundOnAnotherDevice()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);

        Assert.Null(await data.Sessions.FindAsync(result.Token, Guid.NewGuid(), Token));
    }

    [Fact]
    public async Task SessionIsNotFoundAfterItsGameDayEnds()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);
        data.SetLocalNow(NetworkSignInTestData.On(1, 6));

        Assert.Null(await data.Sessions.FindAsync(result.Token, device, Token));
    }

    [Fact]
    public async Task SessionIsFoundUntilJustBeforeItsGameDayEnds()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);
        data.SetLocalNow(NetworkSignInTestData.On(1, 5, 59));

        Assert.NotNull(await data.Sessions.FindAsync(result.Token, device, Token));
    }

    [Fact]
    public async Task EndingTheDeviceSessionsEndsTheSession()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);

        await data.Sessions.EndDeviceSessionsAsync(device, CharacterSessionEndReason.SignedOut, Token);

        Assert.Null(await data.Sessions.FindAsync(result.Token, device, Token));
    }

    [Fact]
    public async Task EndingTheSessionsOfADeviceWithoutSessionsSucceeds()
    {
        var exception = await Record.ExceptionAsync(() => data.Sessions.EndDeviceSessionsAsync(device, CharacterSessionEndReason.SignedOut, Token));

        Assert.Null(exception);
    }

    [Fact]
    public async Task SigningInAgainEndsTheDevicePreviousSession()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var first = await data.SignInAsync(device, network, signedUp.Code);

        await data.SignInAsync(device, network, signedUp.Code);

        Assert.Null(await data.Sessions.FindAsync(first.Token, device, Token));
    }

    [Fact]
    public async Task RefusedSignInEndsTheDevicePreviousSession()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var first = await data.SignInAsync(device, network, signedUp.Code);

        await data.SignInAsync(device, network, "ABCD-EFGH-JKMN");

        Assert.Null(await data.Sessions.FindAsync(first.Token, device, Token));
    }

    [Fact]
    public async Task SigningInOnAnotherDeviceKeepsTheFirstDeviceSession()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var first = await data.SignInAsync(device, network, signedUp.Code);

        await data.SignInAsync(Guid.NewGuid(), network, signedUp.Code);

        Assert.NotNull(await data.Sessions.FindAsync(first.Token, device, Token));
    }

    [Fact]
    public async Task SessionStartIsAttributedToTheCharacter()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);

        var events = await factory.LoadStreamEventsAsync(result.Session!.SessionId);

        Assert.Equal(signedUp.Character.CharacterId.ToString("D"), events.Single().UserName);
    }

    [Fact]
    public async Task SessionEventsHoldNeitherTheAccessCodeNorTheToken()
    {
        var network = await data.DefaultNetworkAsync();
        var signedUp = await data.SignedUpAsync();
        var result = await data.SignInAsync(device, network, signedUp.Code);
        await data.Sessions.EndDeviceSessionsAsync(device, CharacterSessionEndReason.SignedOut, Token);

        var payloads = string.Join('\n', (await factory.LoadStreamEventsAsync(result.Session!.SessionId))
            .Select(e => JsonSerializer.Serialize(e.Data)));

        Assert.Equal((false, false, false),
            (payloads.Contains(signedUp.Code, StringComparison.OrdinalIgnoreCase),
                payloads.Contains(signedUp.Code.Replace("-", ""), StringComparison.OrdinalIgnoreCase),
                payloads.Contains(result.Token!, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task CurrentGameDayBeforeTheEndHourIsThePreviousDate()
    {
        data.SetLocalNow(NetworkSignInTestData.On(1, 2));

        Assert.Equal(AccessCards.AccessCardTestData.Day(0), data.GameDayClock.Current().Date);
    }

    [Fact]
    public async Task GameDayEndSkippedBySpringForwardMovesToTheFirstTimeAfterTheGap()
    {
        await using var host = HostWithGameDayEndingAt("02:30");
        factory.Clock.LocalZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
        factory.Clock.SetLocalNow(new DateTime(2026, 3, 28, 12, 0, 0));

        var gameDay = host.Services.GetRequiredService<IGameDayClock>().Current();

        Assert.Equal(
            new GameDay(new DateOnly(2026, 3, 28), new DateTimeOffset(2026, 3, 29, 1, 0, 0, TimeSpan.Zero)),
            gameDay);
    }

    [Fact]
    public async Task GameDayEndRepeatedByFallBackIsTheLaterStandardTime()
    {
        await using var host = HostWithGameDayEndingAt("02:30");
        factory.Clock.LocalZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
        factory.Clock.SetLocalNow(new DateTime(2026, 10, 24, 12, 0, 0));

        var gameDay = host.Services.GetRequiredService<IGameDayClock>().Current();

        Assert.Equal(
            new GameDay(new DateOnly(2026, 10, 24), new DateTimeOffset(2026, 10, 25, 1, 30, 0, TimeSpan.Zero)),
            gameDay);
    }

    [Fact]
    public async Task StartUpLogsTheGameDayEndAndTheTimeZoneItUses()
    {
        factory.Clock.LocalZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
        factory.Clock.SetLocalNow(new DateTime(2026, 7, 10, 12, 0, 0));
        await using var host = HostWithGameDayEndingAt("05:30");

        using (host.CreateClient())
        {
        }

        Assert.Contains(
            "Game days end at 05:30 in the time zone Europe/Rome; the current game day, 2026-07-10, ends at 2026-07-11T03:30:00.0000000+00:00.",
            factory.LogMessages.Messages);
    }

    private WebApplicationFactory<Program> HostWithGameDayEndingAt(string endsAt) =>
        factory.WithWebHostBuilder(builder => builder.UseSetting("Events:GameDayEndsAt", endsAt));
}
