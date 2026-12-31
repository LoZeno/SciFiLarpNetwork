using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>What game masters see and do with a planted story, and what players never learn of it (SPEC-56).</summary>
[Collection("BreachNews database")]
public sealed class PlantedNewsMarkTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    /// <summary>Of the administrator that the first signed-in character is made with.</summary>
    private const string AdministratorPassword = "local-admin-password-1";

    private const string FeedPath = $"{DevicePath}/news";

    private readonly PlantingTestData _data = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PlantedStoryIsMarkedInTheList()
    {
        await _data.PlantedAsync();

        var story = Assert.Single(await _data.StoriesAsync());

        Assert.Equal((true, PlantingTestData.Byline, "Kira"), (story.IsPlanted, story.DisplayAuthor, story.Author.Name));
    }

    [Fact]
    public async Task DetailsTellWhoPlantedTheStoryAndHow()
    {
        var story = await _data.PlantedAsync();

        Assert.Equal(("Kira", story.SavedAtUtc, 2, 3), (story.Planting!.Hacker.Name, story.Planting.PlantedAtUtc,
            story.Planting.Difficulty, story.Planting.HackerLevel));
    }

    [Fact]
    public async Task DetailsTellTheChallengeAsItWasWhenItWasWon()
    {
        await _data.UnlockAsync();
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { PlantingBonus = 4 });

        var story = await _data.SavedAsync();

        Assert.Equal((4, 2), (story.HackingDifficulty, story.Planting!.Difficulty));
    }

    [Fact]
    public async Task DetailsTellTheChallengeThatWasPlayedWhenTheBonusChangedMeanwhile()
    {
        var challenge = await _data.StartedAsync();
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { PlantingBonus = 9 });
        using var won = await _data.Breaches.Challenges.WinAsync(_data.Hacker, challenge);

        var story = await _data.SavedAsync();

        Assert.Equal(2, story.Planting!.Difficulty);
    }

    [Fact]
    public async Task PlantedStoryNamesItsHackerAsTheOneWhoSavedIt() =>
        Assert.Equal("Kira", (await _data.PlantedAsync()).SavedBy);

    [Fact]
    public async Task EndedStoryIsOffline() =>
        Assert.Equal(NewsStoryStatus.Expired, (await _data.EndedAsync(await _data.PlantedAsync())).Status);

    [Fact]
    public async Task StoryAlreadyOverCannotBeEnded()
    {
        var ended = await _data.EndedAsync(await _data.PlantedAsync());

        Assert.Equal(NewsOutcome.ConcurrentChange, await EndOutcomeAsync(ended));
    }

    [Fact]
    public async Task StoryOfAnAdministratorCannotBeEndedThisWay()
    {
        var author = await _data.News.CreateCharacterAsync("Mira Sol");

        Assert.Equal(NewsOutcome.ConcurrentChange,
            await EndOutcomeAsync(await _data.News.CreateAsync(_data.News.Content(_data.Network, author))));
    }

    [Fact]
    public async Task StoryChangedSinceTheAdministratorLookedIsNotEndedUnseen()
    {
        var seen = await _data.PlantedAsync();
        await EditAsync(seen, PlantingTestData.ContentOf(seen) with { Title = "Edited" });

        Assert.Equal(NewsOutcome.ConcurrentChange, await EndOutcomeAsync(seen));
    }

    [Fact]
    public async Task EditKeepsTheMark()
    {
        var story = await _data.PlantedAsync();

        var edited = await EditAsync(story, PlantingTestData.ContentOf(story) with { Title = "Edited", Byline = " Ensign Poe " });

        Assert.Equal(("Ensign Poe", "Kira"), (edited.Value!.Byline, edited.Value.Planting!.Hacker.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task EditCannotTakeTheBylineAway(string? byline)
    {
        var story = await _data.PlantedAsync();

        Assert.Equal(NewsOutcome.InvalidByline,
            (await EditAsync(story, PlantingTestData.ContentOf(story) with { Byline = byline })).Outcome);
    }

    [Fact]
    public async Task EditCannotGiveABylineToAnotherStory()
    {
        var author = await _data.News.CreateCharacterAsync("Mira Sol");
        var story = await _data.News.CreateAsync(_data.News.Content(_data.Network, author));

        Assert.Equal(NewsOutcome.InvalidByline,
            (await EditAsync(story, PlantingTestData.ContentOf(story) with { Byline = "Admiral Holt" })).Outcome);
    }

    [Fact]
    public async Task AnotherHackerChangesItAtItsDifficulty()
    {
        var other = await _data.BreachedAsync("Vex", hackingLevel: 1);
        var story = await _data.PlantedAsync();
        using var won = await _data.Breaches.Challenges.WinAsync(other,
            await _data.Breaches.Challenges.StartedAsync(other, story.StoryId, target: "newsStory"));
        using var changed = await _data.Breaches.SendAsync(other, HttpMethod.Post,
            $"{BreachNewsTestData.NewsPath}/{story.StoryId:D}/changes",
            new { requestId = Guid.NewGuid(), version = story.Version, title = "All is well", body = "Stay." });

        var stored = await _data.StoredAsync(story.StoryId);

        Assert.Equal(("All is well", PlantingTestData.Byline, 2), (stored.Title, stored.Byline, stored.HackingDifficulty));
    }

    [Fact]
    public async Task LogTellsWhoPlantedWhichStory()
    {
        await _data.PlantedAsync();

        var entry = await EntryAsync();

        Assert.Equal((HackingTarget.NewsStory, PlantingTestData.Title, "Kira", 2),
            (entry.Target, entry.TargetName, entry.Character?.Name, entry.Difficulty));
    }

    [Fact]
    public async Task LogHoldsNoText()
    {
        await _data.PlantedAsync();

        await _log.AssertHoldsNoneOfAsync(PlantingTestData.Body);
    }

    [Theory]
    [InlineData(false, new[] { "edit-news-story", "end-news-story" })]
    [InlineData(true, new[] { "edit-news-story" })]
    public async Task EndingIsOfferedOnlyWhileTheStoryIsOnline(bool isEnded, string[] expected)
    {
        var story = await _data.PlantedAsync();
        if (isEnded)
        {
            await _data.EndedAsync(story);
        }

        using var client = factory.CreateClient();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword);
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            StoryPath(story), token);

        Assert.Equal(expected, (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task AdministratorCanEndTheStory()
    {
        var story = await _data.PlantedAsync();
        using var client = factory.CreateClient();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword);

        using var response = await SendEndAsync(client, token, story);

        Assert.Equal("expired", (await ReadAsync(response)).Property("status").GetString());
    }

    [Fact]
    public async Task ReaderCannotEndTheStory()
    {
        var story = await _data.PlantedAsync();
        using var client = factory.CreateClient();
        await AdministratorAuthenticationFactory.CreateReaderAccountAsync(client,
            await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword));
        var token = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await SendEndAsync(client, token, story);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlayersReadTheStoryUnderItsByline()
    {
        var reader = await _data.ReaderAsync();
        await _data.PlantedAsync();

        var headline = Assert.Single((await _data.DocumentAsync(FeedPath, reader)).Entities());

        Assert.Equal(PlantingTestData.Byline, headline.GetProperty("properties").GetProperty("displayAuthor").GetString());
    }

    [Fact]
    public async Task StoryIsOutOfTheFeedOnceItsLifeIsOver()
    {
        var reader = await _data.ReaderAsync();
        await _data.PlantedAsync();
        factory.Clock.Advance(TimeSpan.FromHours(4));

        Assert.Empty((await _data.DocumentAsync(FeedPath, reader)).Entities());
    }

    /// <remarks>An administrator's story is the comparison: nothing may be in one answer that is not in the other.</remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnswersToPlayersHaveNothingThatOtherStoriesDoNotHave(bool isHacker)
    {
        var character = isHacker ? _data.Hacker : await _data.ReaderAsync();
        var path = isHacker ? BreachNewsTestData.NewsPath : FeedPath;
        var planted = await _data.PlantedAsync();
        var author = await _data.News.CreateCharacterAsync("Mira Sol");
        var ordinary = await _data.News.CreateAsync(_data.News.Content(_data.Network, author));

        Assert.Equal(await PropertyNamesAsync(character, $"{path}/{ordinary.StoryId:D}"),
            await PropertyNamesAsync(character, $"{path}/{planted.StoryId:D}"));
    }

    /// <remarks>Management can only start a story on a whole minute.</remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartToldToPlayersIsAWholeMinute(bool isHacker)
    {
        var character = isHacker ? _data.Hacker : await _data.ReaderAsync();
        var path = isHacker ? BreachNewsTestData.NewsPath : FeedPath;
        var story = await _data.PlantedAsync();

        var startsAt = (await _data.DocumentAsync($"{path}/{story.StoryId:D}", character)).Property("startsAtUtc")
            .GetDateTimeOffset();

        Assert.Equal(0, startsAt.Ticks % TimeSpan.TicksPerMinute);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnswersToPlayersNeverNameTheHacker(bool isStory)
    {
        var reader = await _data.ReaderAsync();
        var story = await _data.PlantedAsync();

        var answer = (await _data.DocumentAsync(isStory ? $"{FeedPath}/{story.StoryId:D}" : FeedPath, reader))
            .Root.GetRawText();

        Assert.Contains(PlantingTestData.Byline, answer, StringComparison.Ordinal);
        Assert.DoesNotContain([_data.Hacker.Summary.CharacterId.ToString("D"), "Kira", "planted"],
            secret => answer.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    private static string StoryPath(NewsStoryDetails story) => $"/local/api/v1/news/{story.StoryId:D}";

    private static Task<HttpResponseMessage> SendEndAsync(HttpClient client, string token, NewsStoryDetails story) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, $"{StoryPath(story)}/end", token,
            new { version = story.Version });

    private async Task<string[]> PropertyNamesAsync(SignedInCharacter character, string path) =>
        [.. NamesIn((await _data.DocumentAsync(path, character)).Root.GetProperty("properties"))];

    private static IEnumerable<string> NamesIn(JsonElement properties) =>
        properties.EnumerateObject().Select(property => property.Name);

    private async Task<NewsOutcome> EndOutcomeAsync(NewsStoryDetails story) =>
        (await _data.News.Stories.EndPlantedStoryAsync(story.StoryId, story.Version, Token)).Outcome;

    private Task<NewsResult<NewsStoryDetails>> EditAsync(NewsStoryDetails story, NewsStoryContent content) =>
        _data.News.Stories.EditStoryAsync(story.StoryId, story.Version, content, Token);

    private async Task<HackingLogEntry> EntryAsync() =>
        Assert.Single(await _log.EntriesAsync(), entry => entry.Kind == HackingLogEntryKind.StoryPlanted);
}
