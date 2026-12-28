using System.Net;
using Marten;
using Marten.Events.Daemon.Coordination;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;

/// <summary>What the challenges that players play leave in the hacking log.</summary>
[Collection("HackingLog database")]
public sealed class HackingLogChallengeTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly PlugDefinition Boost = HackingPlugTestData.Spike with
    {
        Name = "Needle",
        Power = PlugPower.Boost(2, 5)
    };

    private readonly HackingChallengeTestData _challenges = new(factory);
    private readonly HackingPlugTestData _plugs = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task StartNamesTheCharacter()
    {
        var hacker = await StartedAsync();

        Assert.Equal(
            new HackingLogCharacter(hacker.Summary.CharacterId, hacker.Summary.Number, "Kira"),
            (await OnlyEntryAsync()).Character);
    }

    [Fact]
    public async Task StartTellsWhatWasPlayedAndWhere()
    {
        await StartedAsync(level: 3);

        var entry = await OnlyEntryAsync();

        Assert.Equal(
            (HackingLogEntryKind.ChallengeStarted, HackingTarget.Datapad, "Vault", "Network public", "Terminal of Kira", 3, 1),
            (entry.Kind, entry.Target, entry.TargetName, entry.NetworkName, entry.DeviceName, entry.Difficulty,
                entry.CharacterLevel));
    }

    [Fact]
    public async Task StartNamesThePlug()
    {
        await StartedAsync(plugCode: (await _plugs.CreateAsync(Boost)).Code);

        Assert.Equal("Needle", (await OnlyEntryAsync()).PlugName);
    }

    [Fact]
    public async Task WonChallengeIsStartedAndWonOnce()
    {
        var hacker = await _challenges.HackerAsync();
        (await _challenges.WinAsync(hacker, await _challenges.StartedAsync(hacker, _challenges.Targets.Add(1)))).Dispose();

        Assert.Equal([HackingLogEntryKind.ChallengeSucceeded, HackingLogEntryKind.ChallengeStarted], await KindsAsync());
    }

    [Fact]
    public async Task GuaranteeIsStartedAndWonAtTheSameMoment()
    {
        await StartedAsync(plugCode: (await _plugs.CreateAsync()).Code);

        Assert.Equal([HackingLogEntryKind.ChallengeSucceeded, HackingLogEntryKind.ChallengeStarted], await KindsAsync());
    }

    [Fact]
    public async Task EndNamesThePlugToo()
    {
        await StartedAsync(plugCode: (await _plugs.CreateAsync()).Code);

        Assert.Equal("Spike", (await _log.EntriesAsync())[0].PlugName);
    }

    [Fact]
    public async Task GivenUpChallengeFailed()
    {
        var hacker = await _challenges.HackerAsync();
        await _challenges.FailAsync(hacker, _challenges.Targets.Add(1));

        Assert.Equal((HackingLogEntryKind.ChallengeFailed, ChallengeFailure.GivenUp), await LatestAsync());
    }

    [Fact]
    public async Task ChallengeOutOfTimeFailed()
    {
        await _challenges.EndOutOfTimeAsync(await StartedAsync());

        Assert.Equal((HackingLogEntryKind.ChallengeFailed, ChallengeFailure.OutOfTime), await LatestAsync());
    }

    [Fact]
    public async Task ChallengeOfAnEndedSessionFailed()
    {
        (await _challenges.Characters.SendAsync(await StartedAsync(), HttpMethod.Delete,
            $"{DeviceApi.DevicePath}/character-session")).Dispose();

        Assert.Equal((HackingLogEntryKind.ChallengeFailed, ChallengeFailure.SessionEnded), await LatestAsync());
    }

    [Fact]
    public async Task ChallengeWonOnAChangedTargetIsMarked()
    {
        var hacker = await _challenges.HackerAsync();
        var targetId = _challenges.Targets.Add(1);
        var challenge = await _challenges.StartedAsync(hacker, targetId);
        _challenges.Targets.Change(targetId, 9);
        (await _challenges.WinAsync(hacker, challenge)).Dispose();

        Assert.Equal((HackingLogEntryKind.ChallengeTargetChanged, null), await LatestAsync());
    }

    [Fact]
    public async Task ChallengeOnADatapadIsFoundByTheDatapad()
    {
        var hacker = await _challenges.HackerAsync();
        var datapadId = _challenges.Targets.Add(1, name: "Captain's pad");
        await _challenges.FailAsync(hacker, _challenges.Targets.Add(1));
        await _challenges.FailAsync(hacker, datapadId);

        Assert.Equal(["Captain's pad", "Captain's pad"],
            await _log.TargetsAsync(new HackingLogQuery(AllEvents: true, DatapadId: datapadId)));
    }

    [Fact]
    public async Task ChallengeCutOffByTheEndOfTheGameDayIsListedOnThatDay()
    {
        await _challenges.SaveSettingsAsync(HackingSettings.Default with { DurationBaseSeconds = 600 });
        _log.SetNoonOf(0);
        var larpEvent = await _log.EventOnAsync("Today", 0);
        var hacker = await _challenges.HackerAsync();
        factory.Clock.Advance(_log.StartOf(1) - factory.Clock.GetUtcNow() - TimeSpan.FromMinutes(5));
        await _challenges.StartedAsync(hacker, _challenges.Targets.Add(1));
        factory.Clock.Advance(TimeSpan.FromMinutes(6));
        await _challenges.SweepAsync();

        var page = await _log.PageAsync(new HackingLogQuery(larpEvent.EventId, Day: HackingLogTestData.Day(0)));

        Assert.Equal([HackingLogEntryKind.ChallengeFailed, HackingLogEntryKind.ChallengeStarted],
            page.Entries.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task RenamedTargetKeepsItsNameInOldEntries()
    {
        var hacker = await _challenges.HackerAsync();
        var targetId = _challenges.Targets.Add(1);
        var challenge = await _challenges.StartedAsync(hacker, targetId);
        _challenges.Targets.Change(targetId, 1, name: "Safe");
        (await _challenges.GiveUpAsync(hacker, challenge)).Dispose();

        Assert.Equal(["Vault", "Vault"], (await _log.EntriesAsync()).Select(entry => entry.TargetName));
    }

    [Fact]
    public async Task UnregisteredDeviceKeepsItsName()
    {
        await StartedAsync();
        await UnregisterAsync((await OnlyEntryAsync()).DeviceId!.Value);

        Assert.All(await _log.EntriesAsync(), entry => Assert.Equal("Terminal of Kira", entry.DeviceName));
    }

    [Fact]
    public async Task NoCodeIsStored()
    {
        var plug = await _plugs.CreateAsync();
        var hacker = await StartedAsync(plugCode: plug.Code);

        await _log.AssertHoldsNoneOfAsync(plug.Code, hacker.CardCode!);
    }

    [Fact]
    public async Task RebuildFromTheEventsGivesTheSameLog()
    {
        var hacker = await _challenges.HackerAsync();
        await _challenges.FailAsync(hacker, _challenges.Targets.Add(1));
        var before = await _log.EntriesAsync();
        await using (var session = _log.Store.LightweightSession())
        {
            session.DeleteWhere<HackingLogEntryDocument>(entry => entry.Target == HackingTarget.Datapad);
            await session.SaveChangesAsync(Token);
        }

        await factory.Services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase()
            .RebuildProjectionAsync<HackingLogProjection>(Token);

        Assert.Equal(before, await _log.EntriesAsync());
    }

    private async Task<SignedInCharacter> StartedAsync(int level = 1, string? plugCode = null)
    {
        var hacker = await _challenges.HackerAsync();
        await _challenges.StartedAsync(hacker, _challenges.Targets.Add(level), plugCode);
        return hacker;
    }

    private async Task<HackingLogEntry> OnlyEntryAsync() => Assert.Single(await _log.EntriesAsync());

    private async Task<HackingLogEntryKind[]> KindsAsync() => [.. (await _log.EntriesAsync()).Select(entry => entry.Kind)];

    private async Task<(HackingLogEntryKind, ChallengeFailure?)> LatestAsync()
    {
        var latest = (await _log.EntriesAsync())[0];
        return (latest.Kind, latest.Failure);
    }

    private async Task UnregisterAsync(Guid deviceId)
    {
        using var client = DeviceApi.CreateClient(factory);
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        using var response = await DeviceApi.SendAsync(client, HttpMethod.Delete, $"{DeviceApi.DevicesPath}/{deviceId:D}", token);
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
    }
}
