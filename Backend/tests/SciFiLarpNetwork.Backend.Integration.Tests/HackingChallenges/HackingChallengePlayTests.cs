using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges.HackingChallengeTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;

[Collection("HackingChallenges database")]
public sealed class HackingChallengePlayTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const int Seconds = 56;

    private static readonly ErrorSnapshot NotFound = new(HttpStatusCode.NotFound, "errors.notFound");
    private static readonly ErrorSnapshot TargetChanged = new(HttpStatusCode.Conflict, "errors.challengeTargetChanged");
    private static readonly ErrorSnapshot Validation = new(HttpStatusCode.BadRequest, "errors.validation");

    private readonly HackingChallengeTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RightKeysWinAndOpenTheTarget()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);

        using var response = await _data.WinKeyByKeyAsync(hacker, await _data.StartedAsync(hacker, targetId));

        Assert.Equal(("succeeded", true), ((await SnapshotAsync(response)).Outcome, await _data.IsOpenAsync(targetId)));
    }

    [Fact]
    public async Task SuccessSetsNoCooldown()
    {
        var hacker = await _data.HackerAsync();
        (await _data.WinAsync(hacker, await _data.StartedAsync(hacker, _data.Targets.Add(1)))).Dispose();

        Assert.Equal((ChallengeOutcome.Succeeded, null), OutcomeAndCooldown((await _data.EndsAsync(hacker)).Single()));
    }

    [Fact]
    public async Task SuccessIsNotSavedWithoutWhatItOpens()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        var challenge = await _data.StartedAsync(hacker, targetId);
        await _data.BlockOpeningAsync(targetId);

        (await _data.WinAsync(hacker, challenge)).Dispose();

        using var now = await _data.GetAsync(hacker, challenge);
        Assert.Equal(("running", 4L), ((await SnapshotAsync(now)).Outcome, (await SnapshotAsync(now)).Hits));
    }

    [Theory]
    [InlineData(1, 0, 2)]
    [InlineData(1, 2, 3)]
    public async Task HarderTargetDoesNotOpen(int level, int bonus, int levelAtTheEnd)
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(level, bonus);
        var challenge = await _data.StartedAsync(hacker, targetId);
        _data.Targets.Change(targetId, levelAtTheEnd);

        using var response = await _data.WinAsync(hacker, challenge);

        Assert.Equal((TargetChanged, false), (await ErrorAsync(response), await _data.IsOpenAsync(targetId)));
    }

    [Fact]
    public async Task EasierTargetOpens()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(2);
        var challenge = await _data.StartedAsync(hacker, targetId);
        _data.Targets.Change(targetId, 1, bonus: 5);

        using var response = await _data.WinAsync(hacker, challenge);

        Assert.Equal("succeeded", (await SnapshotAsync(response)).Outcome);
    }

    [Fact]
    public async Task TargetThatIsGoneSetsNoCooldown()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        var challenge = await _data.StartedAsync(hacker, targetId);
        _data.Targets.Remove(targetId);

        using var response = await _data.WinAsync(hacker, challenge);

        Assert.Equal((TargetChanged, (ChallengeOutcome.TargetChanged, null)),
            (await ErrorAsync(response), OutcomeAndCooldown((await _data.EndsAsync(hacker)).Single())));
    }

    [Fact]
    public async Task TrackingKeepsTheDifficultyItStartedWith()
    {
        var tracker = await _data.SkilledAsync("Kira", GameFlag.AccessCybersecurity);
        var targetId = _data.Targets.Add(1);
        var challenge = await _data.StartedAsync(tracker, targetId, target: "trackedHacker");
        _data.Targets.Change(targetId, 9);

        using var response = await _data.WinAsync(tracker, challenge);

        Assert.Equal("succeeded", (await SnapshotAsync(response)).Outcome);
    }

    [Fact]
    public async Task RepeatedGroupCountsOnce()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(5);
        await _data.PlayedAsync(hacker, challenge, 1, Keys(5));

        Assert.Equal(6, (await _data.PlayedAsync(hacker, challenge, 1, Keys(5))).NextKey);
    }

    [Fact]
    public async Task HalfHandledGroupIsFinished()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(5);
        await _data.PlayedAsync(hacker, challenge, 1, Keys(3));

        await _data.PlayedAsync(hacker, challenge, 1, Keys(5));

        Assert.Equal([(1, 3), (4, 5)], await GroupsAsync(hacker));
    }

    [Fact]
    public async Task GroupThatSkipsANumberIsRefused()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(5);

        using var response = await _data.SendKeysAsync(hacker, challenge, 2, Keys(1));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.challengeKeysMissing"), await ErrorAsync(response));
    }

    [Fact]
    public async Task GroupsAtTheSameMomentCountEachKeyOnce()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(9);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => _data.PlayedAsync(hacker, challenge, 1, Keys(20))));

        Assert.Equal([(1, 20)], await GroupsAsync(hacker));
    }

    [Fact]
    public async Task KeysBeyondTenSecondsAreTakenWhenTheyAreSentAgain()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(12);
        await _data.PlayedAsync(hacker, challenge, 1, Keys(36));
        Advance(2);

        await _data.PlayedAsync(hacker, challenge, 1, Keys(36));

        Assert.Equal([(1, 30), (31, 36)], await GroupsAsync(hacker));
    }

    [Fact]
    public async Task ThrottledGroupIsNotRecorded()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(12);
        await _data.PlayedAsync(hacker, challenge, 1, Keys(30));

        await _data.PlayedAsync(hacker, challenge, 31, Keys(1));

        Assert.Equal([(1, 30)], await GroupsAsync(hacker));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 401)]
    public async Task ImpossibleGroupIsRefused(int firstKey, int count)
    {
        var (hacker, challenge) = await StartedAsync();

        using var response = await _data.SendKeysAsync(hacker, challenge, firstKey, Keys(count));

        Assert.Equal(Validation, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(9, "running", 31)]
    [InlineData(11, "failed", 1)]
    public async Task KeysCountUntilTenSecondsAfterTheEnd(int secondsAfter, string outcome, int nextKey)
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(Seconds + secondsAfter);

        var answer = await _data.PlayedAsync(hacker, challenge, 1, Keys(40));

        Assert.Equal((outcome, nextKey), (answer.Outcome, answer.NextKey));
    }

    [Fact]
    public async Task PlayerWithNoKeysLeftEndsTheChallengeAtOnce()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(Seconds + 1);

        Assert.Equal("failed", (await _data.PlayedAsync(hacker, challenge, 1, "", noneLeft: true)).Outcome);
    }

    [Fact]
    public async Task ChallengeDoesNotEndBeforeItsTime()
    {
        var (hacker, challenge) = await StartedAsync();
        Advance(Seconds - 2);

        Assert.Equal("running", (await _data.PlayedAsync(hacker, challenge, 1, "", noneLeft: true)).Outcome);
    }

    [Fact]
    public async Task CooldownCountsFromTheEndOfTheTime()
    {
        var (hacker, _) = await StartedAsync();
        var deadline = (await _data.EventsAsync(hacker)).OfType<HackingChallengeStarted>().Single().Terms.DeadlineUtc;
        Advance(Seconds + 40);

        await _data.SweepAsync();

        var end = (await _data.EndsAsync(hacker)).Single();
        Assert.Equal((ChallengeFailure.OutOfTime, deadline, deadline.AddSeconds(120)),
            (end.Failure, end.OccurredAtUtc, end.CooldownUntilUtc));
    }

    [Fact]
    public async Task SweepLeavesARunningChallengeAlone()
    {
        var (hacker, _) = await StartedAsync();
        Advance(Seconds + 5);

        await _data.SweepAsync();

        Assert.Empty(await _data.EndsAsync(hacker));
    }

    [Fact]
    public async Task GivingUpIsAFailure()
    {
        var (hacker, challenge) = await StartedAsync();

        using var response = await _data.GiveUpAsync(hacker, challenge);

        Assert.Equal(("failed", ChallengeFailure.GivenUp),
            ((await SnapshotAsync(response)).Outcome, (await _data.EndsAsync(hacker)).Single().Failure));
    }

    [Fact]
    public async Task ChallengeEndsOnce()
    {
        var (hacker, challenge) = await StartedAsync();
        (await _data.GiveUpAsync(hacker, challenge)).Dispose();
        (await _data.GiveUpAsync(hacker, challenge)).Dispose();
        Advance(Seconds + 20);
        await _data.PlayedAsync(hacker, challenge, 1, Keys(1));

        await _data.SweepAsync();

        Assert.Single(await _data.EndsAsync(hacker));
    }

    [Fact]
    public async Task SigningOutEndsTheChallengeWithACooldown()
    {
        var (hacker, _) = await StartedAsync();

        (await _data.Characters.SendAsync(hacker, HttpMethod.Delete, $"{DevicePath}/character-session")).Dispose();

        var end = (await _data.EndsAsync(hacker)).Single();
        Assert.Equal((ChallengeFailure.SessionEnded, end.OccurredAtUtc.AddSeconds(120)), (end.Failure, end.CooldownUntilUtc));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SessionThatExpiredEndsTheChallengeAtItsExpiry(bool requestComesBeforeTheSweep)
    {
        await _data.SaveSettingsAsync(HackingSettings.Default with { DurationBaseSeconds = 600 });
        var (hacker, _) = await StartedAsync();
        var expiry = await SessionExpiryAsync(hacker);
        factory.Clock.Advance(expiry - factory.Clock.GetUtcNow() - TimeSpan.FromMinutes(5));
        (await _data.GiveUpAsync(hacker, new ChallengeSnapshot(await ChallengeIdAsync(hacker), 0, 0, 0, 0, ""))).Dispose();
        await _data.StartedAsync(hacker, _data.Targets.Add(1));
        Advance(6 * 60);

        if (requestComesBeforeTheSweep)
        {
            (await _data.Characters.SendAsync(hacker, HttpMethod.Get, ChallengesPath)).Dispose();
        }
        else
        {
            await _data.SweepAsync();
        }

        var end = (await _data.EndsAsync(hacker))[^1];
        Assert.Equal((ChallengeFailure.SessionEnded, expiry), (end.Failure, end.OccurredAtUtc));
    }

    [Fact]
    public async Task ChallengeLeftBehindByAnEndedSessionEndsWhenTheSessionDid()
    {
        var (hacker, _) = await StartedAsync();
        Advance(5);
        var sessionEnd = await EndOnlyTheSessionAsync(hacker);
        Advance(10);

        await _data.SweepAsync();

        var end = (await _data.EndsAsync(hacker)).Single();
        Assert.Equal((ChallengeFailure.SessionEnded, sessionEnd), (end.Failure, end.OccurredAtUtc));
    }

    [Fact]
    public async Task CharacterSessionLinksTheChallenges()
    {
        var hacker = await _data.HackerAsync();

        using var response = await _data.Characters.SendAsync(hacker, HttpMethod.Get, $"{DevicePath}/character-session");

        Assert.Equal(ChallengesPath, (await ReadAsync(response)).LinkHref(SirenRelations.HackingChallenges));
    }

    [Fact]
    public async Task RunningChallengeIsFoundAgain()
    {
        var (hacker, challenge) = await StartedAsync();

        using var response = await _data.Characters.SendAsync(hacker, HttpMethod.Get, ChallengesPath);

        var found = Assert.Single((await ReadAsync(response)).Entities());
        Assert.Equal(challenge.Id, found.GetProperty("properties").GetProperty("challengeId").GetGuid());
    }

    [Fact]
    public async Task AnotherSessionOfTheCharacterCannotSeeTheChallenge()
    {
        var (hacker, _) = await StartedAsync();
        var elsewhere = await _data.Characters.SignedInAgainAsync(hacker);

        using var response = await _data.Characters.SendAsync(elsewhere, HttpMethod.Get, ChallengesPath);

        Assert.Empty((await ReadAsync(response)).Entities());
    }

    [Fact]
    public async Task AnotherSessionOfTheCharacterCannotPlayTheChallenge()
    {
        var (hacker, challenge) = await StartedAsync();
        var elsewhere = await _data.Characters.SignedInAgainAsync(hacker);

        using var response = await _data.SendKeysAsync(elsewhere, challenge, 1, Keys(1));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.breachEnded"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AnotherCharacterCannotPlayTheChallenge()
    {
        var (_, challenge) = await StartedAsync();
        var other = await _data.HackerAsync("Vex");

        using var response = await _data.GiveUpAsync(other, challenge);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task DeviceWithoutASessionIsRefused()
    {
        var (hacker, _) = await StartedAsync();
        var signedOut = hacker with { Cookies = hacker.Cookies.Split(';')[0] };

        using var response = await _data.Characters.SendAsync(signedOut, HttpMethod.Get, ChallengesPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnswerHoldsOnlyWhatThePlayerMayKnow()
    {
        var (hacker, challenge) = await StartedAsync();

        using var response = await _data.GetAsync(hacker, challenge);

        Assert.Equal(
            ["challengeId", "hits", "maxKeystrokesPerSecond", "nextKey", "outcome", "requiredHits", "secondsLeft", "target",
                "targetId"],
            (await ReadAsync(response)).Root.GetProperty("properties").EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task RunningChallengeTellsWhatItIsPlayedAgainst()
    {
        var hacker = await _data.HackerAsync();
        var targetId = _data.Targets.Add(1);
        await _data.StartedAsync(hacker, targetId);

        using var response = await _data.Characters.SendAsync(hacker, HttpMethod.Get, ChallengesPath);

        var properties = (await ReadAsync(response)).Entities().Single().GetProperty("properties");
        Assert.Equal(("inbox", targetId),
            (properties.GetProperty("target").GetString(), properties.GetProperty("targetId").GetGuid()));
    }

    [Fact]
    public async Task FailedChallengeTellsTheRestOfTheCooldown()
    {
        var (hacker, challenge) = await StartedAsync();
        (await _data.GiveUpAsync(hacker, challenge)).Dispose();
        Advance(60);

        using var response = await _data.GetAsync(hacker, challenge);

        Assert.InRange((await ReadAsync(response)).Property("cooldownSeconds").GetInt32(), 50, 60);
    }

    [Fact]
    public async Task FailureWithoutACooldownTellsNone()
    {
        await _data.SaveSettingsAsync(HackingSettings.Default with { CooldownSecondsPerDifficulty = 0 });
        var (hacker, challenge) = await StartedAsync();

        using var response = await _data.GiveUpAsync(hacker, challenge);

        Assert.False((await ReadAsync(response)).Root.GetProperty("properties").TryGetProperty("cooldownSeconds", out _));
    }

    [Theory]
    [InlineData("characterId")]
    [InlineData("difficulty")]
    [InlineData("level")]
    [InlineData("requiredHits")]
    [InlineData("deadlineUtc")]
    public async Task ClientCannotSetTheRulesOfAStart(string field)
    {
        var hacker = await _data.HackerAsync();
        var payload = new Dictionary<string, object>
        {
            ["requestId"] = Guid.NewGuid(),
            ["target"] = "inbox",
            ["targetId"] = _data.Targets.Add(1),
            [field] = 1
        };

        using var response = await _data.Characters.SendAsync(hacker, HttpMethod.Post, ChallengesPath, payload);

        Assert.Equal(Validation, await ErrorAsync(response));
    }

    [Theory]
    [InlineData("hits")]
    [InlineData("targetCharacter")]
    [InlineData("targetId")]
    [InlineData("time")]
    [InlineData("outcome")]
    public async Task ClientCannotSetTheResultOfItsKeys(string field)
    {
        var (hacker, challenge) = await StartedAsync();
        var payload = new Dictionary<string, object> { ["firstKey"] = 1, ["keys"] = "A", [field] = 1 };

        using var response = await _data.Characters.SendAsync(
            hacker, HttpMethod.Post, $"{ChallengesPath}/{challenge.Id:D}/keys", payload);

        Assert.Equal(Validation, await ErrorAsync(response));
    }

    [Fact]
    public async Task FloodOfRequestsIsRefused()
    {
        factory.LimitTo("HackingChallenge:RateLimit", 2);
        var (hacker, challenge) = await StartedAsync();
        (await _data.GetAsync(hacker, challenge)).Dispose();

        using var response = await _data.GetAsync(hacker, challenge);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManyChallengeRequests"),
            await ErrorAsync(response));
    }

    [Fact]
    public async Task ChallengeIsRebuiltFromItsEvents()
    {
        var (hacker, challenge) = await StartedAsync();
        (await _data.HitAsync(hacker, challenge, 2)).Dispose();
        (await _data.GiveUpAsync(hacker, challenge)).Dispose();
        var streamId = HackingChallengeRules.StreamId(hacker.Summary.CharacterId);
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var token = TestContext.Current.CancellationToken;

        var saved = await query.LoadAsync<HackingChallengeDocument>(streamId, token);
        var rebuilt = await query.Events.AggregateStreamAsync<HackingChallengeDocument>(streamId, token: token);

        Assert.Equal(JsonSerializer.Serialize(saved), JsonSerializer.Serialize(rebuilt));
    }

    [Fact]
    public async Task EventsOfAChallengeAreLinkedByItsId()
    {
        var (hacker, challenge) = await StartedAsync();
        (await _data.WinKeyByKeyAsync(hacker, challenge)).Dispose();

        var events = await factory.LoadStreamEventsAsync(HackingChallengeRules.StreamId(hacker.Summary.CharacterId));

        Assert.All(events, e => Assert.Equal(challenge.Id.ToString("D"), e.CorrelationId));
    }

    private static (ChallengeOutcome, DateTimeOffset?) OutcomeAndCooldown(HackingChallengeEnded end) =>
        (end.Outcome, end.CooldownUntilUtc);

    private void Advance(int seconds) => factory.Clock.Advance(TimeSpan.FromSeconds(seconds));

    /// <summary>A hacker of level 1 in a challenge of <see cref="Seconds"/>, unless the settings were changed.</summary>
    private async Task<(SignedInCharacter Hacker, ChallengeSnapshot Challenge)> StartedAsync()
    {
        var hacker = await _data.HackerAsync();
        return (hacker, await _data.StartedAsync(hacker, _data.Targets.Add(1)));
    }

    private async Task<(int First, int Last)[]> GroupsAsync(SignedInCharacter hacker) =>
        [.. (await _data.EventsAsync(hacker)).OfType<HackingChallengeKeysPlayed>().Select(played => (played.FirstKey, played.LastKey))];

    private async Task<Guid> ChallengeIdAsync(SignedInCharacter hacker) =>
        (await _data.EventsAsync(hacker)).OfType<HackingChallengeStarted>().Last().ChallengeId;

    private async Task<DateTimeOffset> SessionExpiryAsync(SignedInCharacter hacker)
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return (await CharacterSessionAsync(query, hacker)).ExpiresAtUtc;
    }

    /// <summary>What is left when the server stops after it saved the end of the session and before that of the challenge.</summary>
    private async Task<DateTimeOffset> EndOnlyTheSessionAsync(SignedInCharacter hacker)
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        var ended = new CharacterSessionEnded((await CharacterSessionAsync(session, hacker)).Id,
            CharacterSessionEndReason.SignedOut, null, factory.Clock.GetUtcNow());
        session.Events.Append(ended.SessionId, ended);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ended.OccurredAtUtc;
    }

    private static Task<CharacterSessionDocument> CharacterSessionAsync(IQuerySession query, SignedInCharacter hacker) =>
        query.Query<CharacterSessionDocument>()
            .SingleAsync(session => session.CharacterId == hacker.Summary.CharacterId, TestContext.Current.CancellationToken);
}
