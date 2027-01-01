using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;

[Collection("HackingChallenges database")]
public sealed class HackingChallengeStartTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot AlreadyRunning = new(HttpStatusCode.Conflict, "errors.challengeRunning");
    private static readonly ErrorSnapshot Cooldown = new(HttpStatusCode.Conflict, "errors.challengeCooldown");

    private readonly HackingChallengeTestData _data = new(factory);
    private readonly HackingPlugTestData _plugs = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(1, 0, 5)]
    [InlineData(4, 0, 8)]
    [InlineData(0, 2, 6)]
    [InlineData(1, 2, 7)]
    [InlineData(100_000, 0, 100_004)]
    public async Task HitsComeFromTheLevelWithTheBonus(int level, int bonus, long requiredHits)
    {
        var hacker = await _data.HackerAsync();

        var challenge = await _data.StartedAsync(hacker, _data.Targets.Add(level, bonus));

        Assert.Equal(new ChallengeSnapshot(challenge.Id, requiredHits, 0, 1, 56, "running"), challenge);
    }

    [Fact]
    public async Task EveryImprovementGivesMoreTime()
    {
        var hacker = await _data.SkilledAsync("Kira", GameFlag.AccessHacking, GameFlag.ImprovesHacking, GameFlag.ImprovesHacking);

        Assert.Equal(80, (await _data.StartedAsync(hacker, _data.Targets.Add(1))).SecondsLeft);
    }

    [Fact]
    public async Task TrackingUsesTheCybersecurityLevel()
    {
        var tracker = await _data.SkilledAsync("Kira",
            GameFlag.AccessCybersecurity, GameFlag.ImprovesCybersecurity, GameFlag.AccessHacking);

        Assert.Equal(68, (await _data.StartedAsync(tracker, _data.Targets.Add(1), target: "trackedHacker")).SecondsLeft);
    }

    [Theory]
    [InlineData("inbox", GameFlag.ImprovesHacking, "errors.hackingNotAllowed")]
    [InlineData("inbox", GameFlag.AccessCybersecurity, "errors.hackingNotAllowed")]
    [InlineData("trackedHacker", GameFlag.AccessHacking, "errors.characterSkillRequired")]
    public async Task CharacterWithoutTheAccessSkillIsRefused(string target, GameFlag gameFlag, string code)
    {
        var character = await _data.SkilledAsync("Kira", gameFlag);

        using var response = await _data.StartAsync(character, _data.Targets.Add(1), target: target);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, code), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnprotectedTargetOpensAtOnce()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(0);

        using var response = await _data.StartAsync(hacker, targetId);

        Assert.Equal((HttpStatusCode.NoContent, true, 0),
            (response.StatusCode, await _data.IsOpenAsync(targetId), (await _data.EventsAsync(hacker)).Length));
    }

    [Fact]
    public async Task UnprotectedTargetIsOpenedOnceWhenTheRequestIsRepeated()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(0);
        var requestId = Guid.NewGuid();
        (await _data.StartAsync(hacker, targetId, requestId: requestId)).Dispose();

        using var repeated = await _data.StartAsync(hacker, targetId, requestId: requestId);

        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
    }

    [Fact]
    public async Task UnprotectedTargetThatIsOpenStaysOpenForAnotherRequest()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(0);
        (await _data.StartAsync(hacker, targetId)).Dispose();

        using var again = await _data.StartAsync(hacker, targetId);

        Assert.Equal((HttpStatusCode.NoContent, 1), (again.StatusCode, (await factory.LoadStreamEventsAsync(targetId)).Count));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task UnknownTargetInsideABreachIsRefusedWithoutABreach(string target)
    {
        using var response = await _data.StartAsync(await _data.HackerAsync(), Guid.NewGuid(), target: target);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.breachEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownTargetIsNotFound()
    {
        using var response = await _data.StartAsync(await _data.HackerAsync(), Guid.NewGuid(), target: "datapad");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EmptyRequestIdIsRefused()
    {
        using var response = await _data.StartAsync(await _data.HackerAsync(), _data.Targets.Add(1), requestId: Guid.Empty);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SecondChallengeIsRefusedWhileOneRuns()
    {
        var hacker = await _data.HackerAsync();
        await _data.StartedAsync(hacker, _data.Targets.Add(1));

        using var response = await _data.StartAsync(hacker, _data.Targets.Add(1));

        Assert.Equal(AlreadyRunning, await ErrorAsync(response));
    }

    [Fact]
    public async Task OnlyOneOfTwoStartsAtTheSameMomentWins()
    {
        var hacker = await _data.HackerAsync();
        var (one, other) = (_data.Targets.Add(1), _data.Targets.Add(1));

        var responses = await Task.WhenAll(_data.StartAsync(hacker, one), _data.StartAsync(hacker, other));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task ChallengeThatRanOutDoesNotBlockTheNextOne()
    {
        var hacker = await _data.HackerAsync();
        await _data.StartedAsync(hacker, _data.Targets.Add(1));
        factory.Clock.Advance(TimeSpan.FromSeconds(70));

        Assert.Equal("running", (await _data.StartedAsync(hacker, _data.Targets.Add(1))).Outcome);
    }

    [Fact]
    public async Task StartGoesOnWhenAnotherRequestEndsTheOverdueChallengeFirst()
    {
        var hacker = await _data.HackerAsync();
        await _data.StartedAsync(hacker, _data.Targets.Add(1));
        factory.Clock.Advance(TimeSpan.FromSeconds(70));
        using var overdueCheck = new Barrier(2);
        _data.Targets.BeforeNextFind(() =>
        {
            factory.Clock.FirstReadBarrier = overdueCheck;
            return Task.CompletedTask;
        });
        var start = Task.Run(() => _data.StartAsync(hacker, _data.Targets.Add(1)), TestContext.Current.CancellationToken);
        Assert.True(SpinWait.SpinUntil(() => overdueCheck.ParticipantsRemaining == 1, TimeSpan.FromSeconds(30)));
        await _data.EndOutOfTimeAsync(hacker);

        factory.Clock.ReleaseHeldReader();

        using var response = await start;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedStartSpendsOnePlugUse()
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync(HackingPlugTestData.Spike with { Power = PlugPower.Boost(2, 5) });
        var targetId = _data.Targets.Add(1);
        var requestId = Guid.NewGuid();

        using var first = await _data.StartAsync(hacker, targetId, plug.Code, requestId);
        using var second = await _data.StartAsync(hacker, targetId, plug.Code, requestId);

        Assert.Equal(((await HackingChallengeTestData.SnapshotAsync(first)).Id, 2),
            ((await HackingChallengeTestData.SnapshotAsync(second)).Id, await _plugs.RemainingUsesAsync(plug.Plug.PlugId)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CopyOfAStartGetsTheChallengeThatWasSavedMeanwhile(bool targetIsGoneAfterwards)
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync(HackingPlugTestData.Spike with { UsageMode = PlugUsageMode.SingleUse, RemainingUses = 1 });
        var targetId = _data.Targets.Add(1);
        var requestId = Guid.NewGuid();
        HttpResponseMessage? first = null;
        _data.Targets.BeforeNextFind(async () =>
        {
            first = await _data.StartAsync(hacker, targetId, plug.Code, requestId);
            if (targetIsGoneAfterwards)
            {
                _data.Targets.Remove(targetId);
            }
        });

        using var copy = await _data.StartAsync(hacker, targetId, plug.Code, requestId);

        Assert.Equal((HttpStatusCode.Created, await first!.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)),
            (copy.StatusCode, await copy.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task RequestIdOfAnotherStartIsRefused()
    {
        var hacker = await _data.HackerAsync();
        var requestId = Guid.NewGuid();
        (await _data.StartAsync(hacker, _data.Targets.Add(1), requestId: requestId)).Dispose();

        using var response = await _data.StartAsync(hacker, _data.Targets.Add(1), requestId: requestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task LateCopyOfAClosedStartStartsNothingAndSpendsNoPlug()
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync();
        var requestId = Guid.NewGuid();
        (await _data.CloseStartAsync(hacker, requestId)).Dispose();

        using var late = await _data.StartAsync(hacker, _data.Targets.Add(1), plug.Code, requestId);

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), 0, 3),
            (await ErrorAsync(late), (await _data.EventsAsync(hacker)).Length, await _plugs.RemainingUsesAsync(plug.Plug.PlugId)));
    }

    [Fact]
    public async Task StartClosedWhileItIsHandledStartsNothingAndSpendsNoPlug()
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync();
        var requestId = Guid.NewGuid();
        _data.Targets.BeforeNextFind(async () => (await _data.CloseStartAsync(hacker, requestId)).Dispose());

        using var response = await _data.StartAsync(hacker, _data.Targets.Add(1), plug.Code, requestId);

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), 0, 3),
            (await ErrorAsync(response), (await _data.EventsAsync(hacker)).Length, await _plugs.RemainingUsesAsync(plug.Plug.PlugId)));
    }

    [Fact]
    public async Task ClosingALostStartNamesItsChallengeAndOffersToGiveUp()
    {
        var hacker = await _data.HackerAsync();
        var requestId = Guid.NewGuid();
        using var started = await _data.StartAsync(hacker, _data.Targets.Add(1), requestId: requestId);

        using var response = await _data.CloseStartAsync(hacker, requestId);

        var closed = await ReadAsync(response);
        Assert.Equal((true, (await HackingChallengeTestData.SnapshotAsync(started)).Id, "give-up"),
            (closed.Property("succeeded").GetBoolean(), closed.Property("challengeId").GetGuid(),
                closed.Root.GetProperty("actions")[0].GetProperty("name").GetString()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClosingAStartWithoutAChallengeTellsWhetherItOpenedTheTarget(bool arrived)
    {
        var hacker = await _data.HackerAsync();
        var requestId = Guid.NewGuid();
        if (arrived)
        {
            (await _data.StartAsync(hacker, _data.Targets.Add(0), requestId: requestId)).Dispose();
        }

        using var response = await _data.CloseStartAsync(hacker, requestId);

        var properties = (await ReadAsync(response)).Root.GetProperty("properties");
        Assert.Equal((arrived, false),
            (properties.GetProperty("succeeded").GetBoolean(), properties.TryGetProperty("challengeId", out _)));
    }

    [Fact]
    public async Task ClosingAnEmptyRequestIdIsRefused()
    {
        using var response = await _data.CloseStartAsync(await _data.HackerAsync(), Guid.Empty);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task BoostPlugGivesMoreTime()
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync(HackingPlugTestData.Spike with { Power = PlugPower.Boost(1.5m, 5) });

        Assert.Equal(74, (await _data.StartedAsync(hacker, _data.Targets.Add(5), plug.Code)).SecondsLeft);
    }

    [Fact]
    public async Task GuaranteePlugWinsAtOnceAndOpensTheTarget()
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync();
        var targetId = _data.Targets.Add(5);

        var challenge = await _data.StartedAsync(hacker, targetId, plug.Code);

        Assert.Equal(("succeeded", true), (challenge.Outcome, await _data.IsOpenAsync(targetId)));
    }

    [Fact]
    public async Task PlugTooWeakForTheBonusIsRefusedAndNotSpent()
    {
        var hacker = await _data.HackerAsync();
        var plug = await _plugs.CreateAsync();

        using var response = await _data.StartAsync(hacker, _data.Targets.Add(5, bonus: 1), plug.Code);

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.Conflict, "errors.plugNotApplicable"), 3),
            (await ErrorAsync(response), await _plugs.RemainingUsesAsync(plug.Plug.PlugId)));
    }

    [Fact]
    public async Task TrackingTakesNoPlug()
    {
        var tracker = await _data.SkilledAsync("Kira", GameFlag.AccessCybersecurity);
        var plug = await _plugs.CreateAsync();

        using var response = await _data.StartAsync(tracker, _data.Targets.Add(1), plug.Code, target: "trackedHacker");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.plugNotAccepted"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StartRecordsWhatTheChallengeIsPlayedBy()
    {
        var hacker = await _data.HackerAsync();
        var settings = HackingSettings.Default with { PenaltyCharacterCount = 4 };
        await _data.SaveSettingsAsync(settings);
        var plug = await _plugs.CreateAsync(HackingPlugTestData.Spike with { Power = PlugPower.Boost(2, 5) });
        var targetId = _data.Targets.Add(1, bonus: 2);

        var challenge = await _data.StartedAsync(hacker, targetId, plug.Code);

        var started = (await _data.EventsAsync(hacker)).OfType<HackingChallengeStarted>().Single();
        Assert.Equal(
            (challenge.Id, hacker.Summary.CharacterId, HackingTarget.Inbox, targetId, 1, 2, 3, 1, 3m, plug.Plug.PlugId, settings, 1L, 4),
            (started.ChallengeId, started.CharacterId, started.Target, started.TargetId, started.TargetLevel, started.Bonus,
                started.Difficulty, started.CharacterLevel, started.EffectiveLevel, started.PlugId, started.Settings,
                started.SettingsVersion, started.Characters.Penalties.Length));
    }

    [Fact]
    public async Task FailureBlocksTheTargetForTheProportionalTime()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(2);
        await _data.FailAsync(hacker, targetId);

        var end = (await _data.EndsAsync(hacker)).Single();

        Assert.Equal(end.OccurredAtUtc.AddSeconds(240), end.CooldownUntilUtc);
    }

    [Fact]
    public async Task RefusedStartTellsTheSecondsLeft()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        await _data.FailAsync(hacker, targetId);
        factory.Clock.Advance(TimeSpan.FromSeconds(60));

        using var response = await _data.StartAsync(hacker, targetId);

        Assert.InRange(response.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 50, 60);
    }

    [Fact]
    public async Task RefusedStartDoesNotMakeTheWaitLonger()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        await _data.FailAsync(hacker, targetId);
        factory.Clock.Advance(TimeSpan.FromSeconds(100));
        using var refused = await _data.StartAsync(hacker, targetId);
        Assert.Equal(Cooldown, await ErrorAsync(refused));
        factory.Clock.Advance(TimeSpan.FromSeconds(20));

        Assert.Equal("running", (await _data.StartedAsync(hacker, targetId)).Outcome);
    }

    [Fact]
    public async Task CooldownLeavesOtherTargetsAndCharactersAlone()
    {
        var hacker = await _data.HackerAsync();
        var other = await _data.HackerAsync("Vex");
        var targetId = _data.Targets.Add(1);
        await _data.FailAsync(hacker, targetId);

        using var otherCharacter = await _data.StartAsync(other, targetId);
        using var otherTarget = await _data.StartAsync(hacker, _data.Targets.Add(1));

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.Created), (otherCharacter.StatusCode, otherTarget.StatusCode));
    }

    [Fact]
    public async Task CooldownOutlivesAnotherChallenge()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        await _data.FailAsync(hacker, targetId);
        await _data.FailAsync(hacker, _data.Targets.Add(1));

        using var response = await _data.StartAsync(hacker, targetId);

        Assert.Equal(Cooldown, await ErrorAsync(response));
    }

    [Fact]
    public async Task SettingOfZeroTurnsTheCooldownOff()
    {
        var hacker = await _data.HackerAsync();
        await _data.SaveSettingsAsync(HackingSettings.Default with { CooldownSecondsPerDifficulty = 0 });
        var targetId = _data.Targets.Add(1);
        await _data.FailAsync(hacker, targetId);

        Assert.Equal("running", (await _data.StartedAsync(hacker, targetId)).Outcome);
    }

    [Fact]
    public async Task ChangedSettingsLeaveARunningCooldownAlone()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        await _data.FailAsync(hacker, targetId);
        await _data.SaveSettingsAsync(HackingSettings.Default with { CooldownSecondsPerDifficulty = 0 });

        using var response = await _data.StartAsync(hacker, targetId);

        Assert.Equal(Cooldown, await ErrorAsync(response));
    }

    [Fact]
    public async Task ScriptCannotStartChallengesWithoutEnd()
    {
        var hacker = await _data.HackerAsync();
        for (var start = 0; start < 10; start++)
        {
            await _data.FailAsync(hacker, _data.Targets.Add(1));
        }

        using var response = await _data.StartAsync(hacker, _data.Targets.Add(1));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManyChallenges"), await ErrorAsync(response));
    }
}
