using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Who may plant a story in a breached network, at what price, and what the story becomes (SPEC-56).</summary>
[Collection("BreachNews database")]
public sealed class StoryPlantingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string PlantingRelation = "urn:scifilarnetwork:rels:breach-planting";

    private static readonly ErrorSnapshot NotAllowed = new(HttpStatusCode.Forbidden, "errors.plantingNotAllowed");
    private static readonly ErrorSnapshot Locked = new(HttpStatusCode.Forbidden, "errors.plantingLocked");
    private static readonly ErrorSnapshot TargetChanged = new(HttpStatusCode.Conflict, "errors.challengeTargetChanged");
    private static readonly ErrorSnapshot StillLive = new(HttpStatusCode.Conflict, "errors.plantedStoryLive");

    private readonly PlantingTestData _data = new(factory);

    public static TheoryData<string, object> ValuesHackersCannotSend => new()
    {
        { "authorId", Guid.NewGuid() },
        { "networkId", Guid.NewGuid() },
        { "startsAt", "2030-01-01T00:00:00Z" },
        { "endsAt", "2030-01-01T00:00:00Z" },
        { "hackingDifficulty", 1 },
        { "outcome", "succeeded" }
    };

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public async Task NewsOffersPlantingFromTheMinimumLevel(int hackingLevel, bool isOffered)
    {
        await _data.StartAsync(hackingLevel);

        var news = await _data.DocumentAsync(BreachNewsTestData.NewsPath);

        Assert.Equal(isOffered, news.Root.GetRawText().Contains(PlantingRelation, StringComparison.Ordinal));
    }

    [Fact]
    public async Task HackerBelowTheMinimumLevelGetsNoChallenge()
    {
        await _data.StartAsync(hackingLevel: 2);

        Assert.Equal(NotAllowed, await _data.ChallengeRefusalAsync());
    }

    [Fact]
    public async Task HackerBelowTheMinimumLevelCannotReadWhatPlantingNeeds()
    {
        await _data.StartAsync(hackingLevel: 2);

        Assert.Equal(NotAllowed,
            await _data.Breaches.RefusalAsync(_data.Hacker, HttpMethod.Get, PlantingTestData.PlantingPath));
    }

    [Fact]
    public async Task ChangedMinimumLevelCountsAtOnce()
    {
        await _data.StartAsync(hackingLevel: 2);
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { MinimumPlantingLevel = 2 });

        using var response = await _data.StartChallengeAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ChallengeWonBeforeTheMinimumWasRaisedStaysGood()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        await RaiseTheMinimumAsync();

        using var response = await _data.SendAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task WinAfterTheMinimumWasRaisedIsRefused()
    {
        await _data.StartAsync();
        var challenge = await _data.StartedAsync();
        await RaiseTheMinimumAsync();

        using var response = await _data.Breaches.Challenges.WinAsync(_data.Hacker, challenge);

        Assert.Equal(TargetChanged, await ErrorAsync(response));
    }

    [Fact]
    public async Task WinAfterTheMinimumWasRaisedUnlocksNothing()
    {
        await _data.StartAsync();
        var challenge = await _data.StartedAsync();
        await RaiseTheMinimumAsync();
        using var won = await _data.Breaches.Challenges.WinAsync(_data.Hacker, challenge);

        Assert.Equal(Locked, await _data.RefusalAsync());
    }

    [Fact]
    public async Task PlugIsRefused()
    {
        await _data.StartAsync();
        var plug = await new HackingPlugTestData(factory).CreateAsync();

        Assert.Equal("errors.plugNotAccepted", (await _data.ChallengeRefusalAsync(plugCode: plug.Code)).Code);
    }

    [Fact]
    public async Task NewsServiceOfAnotherNetworkHasNoChallenge()
    {
        await _data.StartAsync();
        var other = await _data.Breaches.NetworkAsync(code: "other");

        Assert.Equal(HttpStatusCode.NotFound, (await _data.ChallengeRefusalAsync(other.NetworkId)).Status);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(3, 5)]
    public async Task DifficultyIsTheNetworksLevelAndTheBonus(int networkLevel, int difficulty)
    {
        await _data.StartAsync(networkLevel: networkLevel);

        Assert.Equal(difficulty, (await _data.PlantedAsync()).HackingDifficulty);
    }

    [Fact]
    public async Task NetworkWithoutProtectionStillNeedsAChallengeWithoutABonus()
    {
        await _data.StartAsync();
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { PlantingBonus = 0 });

        Assert.Equal(1, (await _data.PlantedAsync()).HackingDifficulty);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, null)]
    public async Task LevelIsToldOnlyWhileTheSettingsShowLevels(bool showsLevels, int? expected)
    {
        await _data.StartAsync();
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showsLevels });

        var properties = (await _data.DocumentAsync(PlantingTestData.PlantingPath)).Root.GetProperty("properties");

        Assert.Equal(expected, properties.TryGetProperty("level", out var level) ? level.GetInt32() : null);
    }

    [Fact]
    public async Task StoryNeedsAWonChallenge()
    {
        await _data.StartAsync();

        Assert.Equal(Locked, await _data.RefusalAsync());
    }

    [Fact]
    public async Task EditorIsOfferedOnceTheChallengeIsWon()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();

        Assert.Equal(["plant-story", "preview-body", "close-request"],
            (await _data.DocumentAsync(PlantingTestData.PlantingPath)).ActionNames());
    }

    [Fact]
    public async Task ChallengeWonInAnEarlierBreachDoesNotCount()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        await _data.BreachAgainAsync();

        Assert.Equal(Locked, await _data.RefusalAsync());
    }

    [Fact]
    public async Task ChallengeWonByAnotherHackerDoesNotCount()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();

        Assert.Equal(Locked, await _data.RefusalAsync(hacker: await _data.BreachedAsync("Vex")));
    }

    [Fact]
    public async Task WonChallengeStaysOpenWithoutPlayingAgain()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();

        using var response = await _data.StartChallengeAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task OneChallengeGivesOneStory()
    {
        await _data.StartAsync();
        await _data.EndedAsync(await _data.PlantedAsync());

        Assert.Equal(Locked, await _data.RefusalAsync("Another"));
    }

    [Fact]
    public async Task StoryHasTheTextAndBylineOfTheHacker()
    {
        await _data.StartAsync();

        var story = await _data.PlantedAsync("  Reactor leaks ", byline: " Admiral Holt ");

        Assert.Equal((PlantingTestData.Title, PlantingTestData.Body, PlantingTestData.Byline),
            (story.Title, story.Body, story.Byline));
    }

    [Fact]
    public async Task StoryLivesForTheTimeOfTheSettings()
    {
        await _data.StartAsync();
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { PlantedStoryHours = 7 });

        var story = await _data.PlantedAsync();

        Assert.Equal(TimeSpan.FromHours(7), story.EndsAtUtc - story.StartsAtUtc);
    }

    [Fact]
    public async Task ChangedSettingsLeaveAStoryAlreadyOnlineAlone()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        await _data.Breaches.Challenges.SaveSettingsAsync(
            HackingSettings.Default with { PlantedStoryHours = 1, PlantingBonus = 9 });

        Assert.Equivalent(story, await _data.StoredAsync(story.StoryId), strict: true);
    }

    [Theory]
    [MemberData(nameof(ValuesHackersCannotSend))]
    public async Task AnyOtherValueIsRefused(string name, object value)
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        var request = new Dictionary<string, object>
        {
            ["requestId"] = Guid.NewGuid(),
            ["title"] = PlantingTestData.Title,
            ["body"] = PlantingTestData.Body,
            ["byline"] = PlantingTestData.Byline,
            [name] = value
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await _data.Breaches.RefusalAsync(_data.Hacker, HttpMethod.Post,
            $"{PlantingTestData.PlantingPath}/stories", request)).Status);
    }

    [Theory]
    [InlineData(null, PlantingTestData.Body, PlantingTestData.Byline, "errors.invalidNewsTitle")]
    [InlineData(PlantingTestData.Title, " ", PlantingTestData.Byline, "errors.invalidNewsBody")]
    [InlineData(PlantingTestData.Title, PlantingTestData.Body, " ", "errors.invalidByline")]
    [InlineData(PlantingTestData.Title, "![Map](https://example.org/map.png)", PlantingTestData.Byline,
        "errors.playerMediaNotAllowed")]
    public async Task InvalidTextIsRefused(string? title, string body, string byline, string expected)
    {
        await _data.StartAsync();
        await _data.UnlockAsync();

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, expected), await _data.RefusalAsync(title, body, byline));
    }

    [Fact]
    public async Task LibraryPictureIsRefused()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        var picture = await _data.News.UploadPictureAsync();

        Assert.Equal("errors.playerMediaNotAllowed", (await _data.RefusalAsync(body: NewsTestData.Embed(picture))).Code);
    }

    [Fact]
    public async Task RefusedTextLeavesTheChallengeWon()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        await _data.RefusalAsync(title: " ");

        Assert.Equal(PlantingTestData.Title, (await _data.SavedAsync()).Title);
    }

    [Fact]
    public async Task SecondStoryIsRefusedBeforeAnyChallengeWhileTheFirstLives()
    {
        await _data.StartAsync();
        await _data.PlantedAsync();

        Assert.Equal(StillLive, await _data.ChallengeRefusalAsync());
    }

    [Fact]
    public async Task SecondStoryIsRefusedInALaterBreachWhileTheFirstLives()
    {
        await _data.StartAsync();
        await _data.PlantedAsync();
        await _data.BreachAgainAsync();

        Assert.Equal(StillLive, await _data.ChallengeRefusalAsync());
    }

    [Fact]
    public async Task SecondStoryIsRefusedWhenAGameMasterPutsTheFirstBackOnlineAfterTheWin()
    {
        await _data.StartAsync();
        var first = await _data.PlantedAsync();
        var ended = await _data.EndedAsync(first);
        await _data.UnlockAsync();
        var putBack = await _data.News.Stories.EditStoryAsync(ended.StoryId, ended.Version, PlantingTestData.ContentOf(first),
            TestContext.Current.CancellationToken);
        Assert.Equal(NewsStoryStatus.Active, putBack.Value?.Status);

        Assert.Equal(StillLive, await _data.RefusalAsync("Another"));
    }

    [Fact]
    public async Task AnotherHackerCanPlantWhileTheFirstStoryLives()
    {
        await _data.StartAsync();
        var other = await _data.BreachedAsync("Vex");
        await _data.PlantedAsync();

        var story = await _data.PlantedAsync("Another", hacker: other);

        Assert.Equal("Vex", story.Author.Name);
    }

    [Fact]
    public async Task SecondStoryIsAllowedOnceAGameMasterEndedTheFirst()
    {
        await _data.StartAsync();
        await _data.EndedAsync(await _data.PlantedAsync());

        Assert.Equal("Another", (await _data.PlantedAsync("Another")).Title);
    }

    [Fact]
    public async Task SecondStoryIsAllowedOnceTheLifeOfTheFirstIsOver()
    {
        await _data.StartAsync();
        await _data.PlantedAsync();
        factory.Clock.Advance(TimeSpan.FromHours(4));
        await _data.BreachAgainAsync();

        Assert.Equal("Another", (await _data.PlantedAsync("Another")).Title);
    }

    [Fact]
    public async Task FailureMakesTheHackerWaitForTheNewsService()
    {
        await _data.StartAsync();
        using var gaveUp = await _data.Breaches.Challenges.GiveUpAsync(_data.Hacker, await _data.StartedAsync());

        Assert.Equal("errors.challengeCooldown", (await _data.ChallengeRefusalAsync()).Code);
    }

    [Fact]
    public async Task StorySentAgainIsPlantedOnce()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        var requestId = Guid.NewGuid();
        using var first = await _data.SendAsync(requestId: requestId);

        using var second = await _data.SendAsync(requestId: requestId);

        Assert.Equal((await _data.StoriesAsync()).Single().StoryId, (await ReadAsync(second)).Property("storyId").GetGuid());
    }

    [Fact]
    public async Task TwoStoriesAtTheSameMomentGiveOne()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        factory.NextCommit.ArmBeforeSaveOf<NewsStoryPlanted>(() => _data.SavedAsync("First"));

        await _data.RefusalAsync("Second");

        Assert.Equal(["First"], (await _data.StoriesAsync()).Select(story => story.Title));
    }

    [Fact]
    public async Task StorySavedWhileTheBreachEndsIsRefused()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        factory.NextCommit.ArmBeforeSaveOf<BreachStoryPlanted>(() => _data.Breaches.LeaveAsync(_data.Hacker));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _data.RefusalAsync()).Status);
    }

    [Fact]
    public async Task ClosedRequestIsNeverCarriedOut()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();
        var requestId = Guid.NewGuid();
        using var closed = await _data.Breaches.SendAsync(_data.Hacker, HttpMethod.Post,
            $"{PlantingTestData.PlantingPath}/closed-requests", new { requestId });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"),
            await _data.RefusalAsync(requestId: requestId));
    }

    [Fact]
    public async Task PreviewShowsTheTextBeingWritten()
    {
        await _data.StartAsync();
        await _data.UnlockAsync();

        using var response = await PreviewAsync();

        Assert.Single((await ReadAsync(response)).Property("blocks").EnumerateArray());
    }

    [Fact]
    public async Task PreviewNeedsAWonChallenge()
    {
        await _data.StartAsync();

        using var response = await PreviewAsync();

        Assert.Equal(Locked, await ErrorAsync(response));
    }

    private Task<HttpResponseMessage> PreviewAsync() =>
        _data.Breaches.SendAsync(_data.Hacker, HttpMethod.Post, $"{PlantingTestData.PlantingPath}/body-preview",
            new { body = PlantingTestData.Body });

    private Task RaiseTheMinimumAsync() =>
        _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { MinimumPlantingLevel = 4 });
}
