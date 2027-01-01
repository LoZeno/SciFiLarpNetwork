using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>How a breach starts, whom its routes serve, and each way it ends (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class BreachApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Closed = new(HttpStatusCode.Unauthorized, "errors.breachEnded");

    private readonly BreachTestData _data = new(factory);
    private readonly NetworkSignInTestData _signIn = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task NetworkWithoutProtectionIsBreachedAtOnce()
    {
        var hacker = await _data.BreachedAsync();

        Assert.Equal(HttpStatusCode.OK, await _data.StatusAsync(hacker, BreachTestData.BreachPath));
    }

    [Fact]
    public async Task ProtectedNetworkIsBreachedByAWonChallenge()
    {
        var network = await _data.NetworkAsync(level: 1);
        var hacker = await _data.HackingAsync(await _data.Challenges.HackerAsync(), network);
        (await _data.Challenges.WinKeyByKeyAsync(hacker,
            await _data.Challenges.StartedAsync(hacker, network.NetworkId, target: "network"))).Dispose();

        Assert.Equal(HttpStatusCode.OK, await _data.StatusAsync(hacker, BreachTestData.BreachPath));
    }

    [Fact]
    public async Task CharacterSessionWithoutABreachIsRefused()
    {
        var character = await _data.Challenges.HackerAsync();

        Assert.Equal(Closed, await _data.RefusalAsync(character, HttpMethod.Get, BreachTestData.BreachPath));
    }

    [Fact]
    public async Task ReloadWithinTwoMinutesGoesOn()
    {
        var hacker = await _data.BreachedAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(119));

        Assert.Equal(HttpStatusCode.OK, await _data.StatusAsync(hacker, BreachTestData.BreachPath));
    }

    public static TheoryData<BreachEnding, HackingSessionEndReason> Endings => new()
    {
        { BreachEnding.Leave, HackingSessionEndReason.Left },

        { BreachEnding.Silence, HackingSessionEndReason.Silent },
        { BreachEnding.SignInScreen, HackingSessionEndReason.Left },
        { BreachEnding.HackingAccess, HackingSessionEndReason.DeviceTakenOver },
        { BreachEnding.Retired, HackingSessionEndReason.Refused },
        { BreachEnding.Unregistered, HackingSessionEndReason.Refused },
        { BreachEnding.CardPrintedAgain, HackingSessionEndReason.CardPrintedAgain },
        { BreachEnding.NetworkDisabled, HackingSessionEndReason.NetworkClosed },
        { BreachEnding.NetworkTakenFromDevice, HackingSessionEndReason.NetworkClosed }
    };

    [Theory]
    [MemberData(nameof(Endings))]
    public async Task BreachIsClosedAfterEachWayItEnds(BreachEnding ending, HackingSessionEndReason reason)
    {
        var network = await _data.NetworkAsync(level: 0);
        var hacker = await _data.BreachedAsync(network);
        await EndAsync(hacker, network, ending);

        Assert.Equal((Closed, reason),
            (await _data.RefusalAsync(hacker, HttpMethod.Get, BreachTestData.BreachPath),
                Assert.Single(await _data.EndReasonsAsync(hacker, network))));
    }

    [Fact]
    public async Task ReplacedCredentialsEndTheBreachOpenedWithThem()
    {
        var network = await _data.NetworkAsync(level: 0);
        var hacker = await _data.HackingWithPasswordAsync(network);
        await _data.CreateCredentialsAsync(hacker, "second-password");

        Assert.Equal((Closed, HackingSessionEndReason.CredentialsChanged),
            (await _data.RefusalAsync(hacker, HttpMethod.Get, BreachTestData.BreachPath),
                Assert.Single(await _data.EndReasonsAsync(hacker, network))));
    }

    [Fact]
    public async Task UnregisteredDeviceEndsItsBreachAtOnce()
    {
        var network = await _data.NetworkAsync(level: 0);
        var hacker = await _data.BreachedAsync(network);
        await _data.UnregisterDeviceAsync(network);

        Assert.Equal([HackingSessionEndReason.DeviceUnregistered], await _data.EndReasonsAsync(hacker, network));
    }

    [Fact]
    public async Task BreachEndsWithTheGameDay()
    {
        var network = await _data.NetworkAsync(level: 0);
        var hacker = await _data.Challenges.HackerAsync();
        factory.Clock.SetLocalNow(NetworkSignInTestData.On(1, 5, 59));
        hacker = await _data.HackingAsync(hacker, network);
        _data.Characters.EndGameDay();

        Assert.Equal((Closed, HackingSessionEndReason.Expired),
            (await _data.RefusalAsync(hacker, HttpMethod.Get, BreachTestData.BreachPath),
                Assert.Single(await _data.EndReasonsAsync(hacker, network))));
    }

    [Fact]
    public async Task ServerThatWasDownEndsTheBreachAtTheMomentItWasOver()
    {
        var network = await _data.NetworkAsync(level: 0);
        var hacker = await _data.BreachedAsync(network);
        factory.Clock.Advance(TimeSpan.FromHours(1));
        await _data.SweepAsync();

        var ended = (await _data.EventsAsync(hacker, network)).OfType<BreachEnded>().Single();
        Assert.InRange(ended.OccurredAtUtc - ended.StartedAtUtc, TimeSpan.FromSeconds(110), TimeSpan.FromSeconds(130));
    }

    [Fact]
    public async Task SweepLeavesALiveBreachAlone()
    {
        var hacker = await _data.BreachedAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(100));
        await _data.SweepAsync();

        Assert.Equal(HttpStatusCode.OK, await _data.StatusAsync(hacker, BreachTestData.BreachPath));
    }

    [Fact]
    public async Task SecondBreachOfTheNetworkOnAnotherDeviceEndsTheFirst()
    {
        var network = await _data.NetworkAsync(level: 0);
        var first = await _data.BreachedAsync(network);
        var second = await _data.HackingAsync(first, network);

        Assert.Equal((Closed, HttpStatusCode.OK),
            (await _data.RefusalAsync(first, HttpMethod.Get, BreachTestData.BreachPath),
                await _data.StatusAsync(second, BreachTestData.BreachPath)));
    }

    [Fact]
    public async Task BreachWonWhileTheHackerLeavesIsNotLeftOpen()
    {
        var network = await _data.NetworkAsync(level: 1);
        var hacker = await _data.HackingAsync(await _data.Challenges.HackerAsync(), network);
        var challenge = await _data.Challenges.StartedAsync(hacker, network.NetworkId, target: "network");
        factory.NextCommit.ArmBeforeSaveOf<BreachStarted>(() =>
        {
            // The end of the challenge comes after that of the session, and would make the win lose its own race.
            factory.NextCommit.FailNextSaveOf<HackingChallengeEnded>();
            return _data.LeaveAsync(hacker);
        });
        (await _data.Challenges.WinAsync(hacker, challenge)).Dispose();

        Assert.False(await IsLeftOpenAsync(hacker, network));
    }

    [Fact]
    public async Task BreachWonWhileTheSessionEndsIsNotLeftOpen()
    {
        var network = await _data.NetworkAsync(level: 1);
        var hacker = await _data.HackingAsync(await _data.Challenges.HackerAsync(), network);
        var challenge = await _data.Challenges.StartedAsync(hacker, network.NetworkId, target: "network");
        factory.NextCommit.ArmBeforeSaveOf<HackingSessionEnded>(async () =>
            (await _data.Challenges.WinAsync(hacker, challenge)).Dispose());
        await _data.LeaveAsync(hacker);

        Assert.Equal([HackingSessionEndReason.Left], await _data.EndReasonsAsync(hacker, network));
    }

    [Fact]
    public async Task BreachOfAnotherNetworkEndsNothing()
    {
        var first = await _data.BreachedAsync();
        await _data.HackingAsync(first, await _data.NetworkAsync(level: 0, code: "other"));

        Assert.Equal(HttpStatusCode.OK, await _data.StatusAsync(first, BreachTestData.BreachPath));
    }

    [Fact]
    public async Task BreachByAnotherCharacterEndsNothing()
    {
        var network = await _data.NetworkAsync(level: 0);
        var first = await _data.BreachedAsync(network);
        await _data.HackingAsync(await _data.Challenges.HackerAsync("Vex"), network);

        Assert.Equal(HttpStatusCode.OK, await _data.StatusAsync(first, BreachTestData.BreachPath));
    }

    [Theory]
    [InlineData(BreachEnding.Leave)]
    [InlineData(BreachEnding.Silence)]
    [InlineData(BreachEnding.HackingAccess)]
    public async Task ChallengeRunningInTheBreachFailsWithItsCooldown(BreachEnding ending)
    {
        await _data.Challenges.SaveSettingsAsync(HackingSettings.Default with { DurationBaseSeconds = 600 });
        var network = await _data.NetworkAsync(level: 0);
        var hacker = await _data.BreachedAsync(network);
        await _data.Challenges.StartedAsync(hacker, _data.Challenges.Targets.Add(1));
        await EndAsync(hacker, network, ending);
        await _data.SweepAsync();

        var ended = Assert.Single(await _data.Challenges.EndsAsync(hacker));
        Assert.Equal((ChallengeFailure.SessionEnded, true), (ended.Failure, ended.CooldownUntilUtc is not null));
    }

    [Fact]
    public async Task ChallengeInTheFirstBreachFailsWhenASecondStarts()
    {
        await _data.Challenges.SaveSettingsAsync(HackingSettings.Default with { DurationBaseSeconds = 600 });
        var network = await _data.NetworkAsync(level: 0);
        var first = await _data.BreachedAsync(network);
        await _data.Challenges.StartedAsync(first, _data.Challenges.Targets.Add(1));
        await _data.HackingAsync(first, network);

        Assert.Equal(ChallengeFailure.SessionEnded, Assert.Single(await _data.Challenges.EndsAsync(first)).Failure);
    }

    [Fact]
    public async Task EndedBreachTakesNoMoreChallenges()
    {
        var hacker = await _data.BreachedAsync();
        await _data.LeaveAsync(hacker);

        using var response = await _data.Challenges.StartAsync(hacker, _data.Challenges.Targets.Add(1));

        Assert.Equal(Closed, await ErrorAsync(response));
    }

    [Fact]
    public async Task HackingLogTellsWhenTheBreachStartedAndEnded()
    {
        var hacker = await _data.BreachedAsync();
        await _data.LeaveAsync(hacker);

        Assert.Equal([(HackingLogEntryKind.BreachEnded, "Network enemy"), (HackingLogEntryKind.BreachStarted, "Network enemy")],
            (await _log.EntriesAsync()).Select(entry => (entry.Kind, entry.TargetName)));
    }

    [Fact]
    public async Task HackingLogGivesEveryEntryOfABreachItsIdentifier()
    {
        var hacker = await _data.BreachedAsync();
        await _data.Challenges.FailAsync(hacker, _data.Challenges.Targets.Add(1));
        await _data.LeaveAsync(hacker);

        var entries = await _log.EntriesAsync();

        Assert.Equal((4, true, 1),
            (entries.Count, entries.All(entry => entry.BreachId is not null), entries.Select(entry => entry.BreachId).Distinct().Count()));
    }

    [Fact]
    public async Task BreachSaysNothingAboutTheHacker()
    {
        var hacker = await _data.BreachedAsync();

        using var response = await _data.SendAsync(hacker, HttpMethod.Get, BreachTestData.BreachPath);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal((false, false),
            (body.Contains("Kira", StringComparison.OrdinalIgnoreCase),
                body.Contains(hacker.Summary.CharacterId.ToString("D"), StringComparison.OrdinalIgnoreCase)));
    }

    private async Task<bool> IsLeftOpenAsync(SignedInCharacter hacker, NetworkSummary network)
    {
        var events = await _data.EventsAsync(hacker, network);
        return events.OfType<BreachStarted>().Count() > events.OfType<BreachEnded>().Count();
    }

    private async Task EndAsync(SignedInCharacter hacker, NetworkSummary network, BreachEnding ending)
    {
        switch (ending)
        {
            case BreachEnding.Leave:
                await _data.LeaveAsync(hacker);
                break;

            case BreachEnding.Silence:
                factory.Clock.Advance(BreachRules.MaximumSilence);
                break;
            case BreachEnding.SignInScreen:
                (await _data.SendAsync(hacker, HttpMethod.Delete, $"{DevicePath}/character-session")).Dispose();
                break;
            case BreachEnding.HackingAccess:
                (await _data.AccessAsync(hacker, network.NetworkId, new { accessCode = "ABCD-EFGH-JKMN" })).Dispose();
                break;
            case BreachEnding.Retired:
                await _signIn.ChangeAsync(hacker.Summary, definition => definition with { Status = CharacterStatus.Retired });
                break;
            case BreachEnding.Unregistered:
                await _signIn.UnregisterAsync(
                    new SignedUpCharacter(hacker.Event!, hacker.Summary, hacker.CardCode!), dayIndex: 0);
                break;
            case BreachEnding.CardPrintedAgain:
                await _data.Characters.PrintCardAgainAsync(hacker);
                break;
            case BreachEnding.NetworkDisabled:
                await _data.DisableAsync(network);
                break;
            case BreachEnding.NetworkTakenFromDevice:
                await _data.TakeNetworkFromDeviceAsync(network);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(ending), ending, null);
        }
    }
}

public enum BreachEnding
{
    Leave,
    Silence,
    SignInScreen,
    HackingAccess,
    Retired,
    Unregistered,
    CardPrintedAgain,
    NetworkDisabled,
    NetworkTakenFromDevice
}
