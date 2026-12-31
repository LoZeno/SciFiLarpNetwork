using System.Net;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Who can flag a planted story as fake, and what everyone learns of it (SPEC-71).</summary>
[Collection("BreachNews database")]
public sealed class FakeNewsFlagTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    /// <summary>Of the administrator that the first signed-in character is made with.</summary>
    private const string AdministratorPassword = "local-admin-password-1";

    private const string FeedPath = $"{DevicePath}/news";

    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");
    private static readonly ErrorSnapshot NotActive = new(HttpStatusCode.NotFound, "errors.notFound");

    private readonly PlantingTestData _data = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public async Task DefenderFlagsStoriesOfHackersUpToTheirOwnLevel(int hackingLevel, bool isFlagged)
    {
        await _data.StartAsync(hackingLevel);
        var story = await _data.PlantedAsync();
        var defender = await DefenderAsync(level: 3);

        await CheckedAsync(defender, story);

        Assert.Equal(isFlagged, (await _data.StoredAsync(story.StoryId)).FakeFlag is not null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RealStoryIsNeverFlagged(bool isChangedByHacker)
    {
        await _data.StartAsync();
        var story = await OrdinaryStoryAsync();
        if (isChangedByHacker)
        {
            await ChangeByHackerAsync(story);
        }

        await CheckedAsync(await DefenderAsync(level: 5), story);

        Assert.Null((await _data.StoredAsync(story.StoryId)).FakeFlag);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnswerWithoutProofDoesNotTellWhy(bool isChangedByHacker)
    {
        await _data.StartAsync(hackingLevel: 4);
        var planted = await _data.PlantedAsync();
        var real = await OrdinaryStoryAsync();
        if (isChangedByHacker)
        {
            await ChangeByHackerAsync(real);
        }

        var defender = await DefenderAsync(level: 3);

        Assert.Equal(await AnswerAsync(defender, real), await AnswerAsync(defender, planted));
    }

    [Fact]
    public async Task CheckWithoutProofChangesNothingInTheFeed()
    {
        await _data.StartAsync(hackingLevel: 4);
        var story = await _data.PlantedAsync();
        var defender = await DefenderAsync(level: 3);
        var before = await FeedTextAsync(defender, story);

        await CheckedAsync(defender, story);

        Assert.Equal(before, await FeedTextAsync(defender, story));
    }

    [Fact]
    public async Task StrongerDefenderFindsTheProofThatAnotherDidNot()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        await CheckedAsync(await DefenderAsync("Dana", level: 2), story);

        await CheckedAsync(await DefenderAsync("Rook", level: 3), story);

        Assert.Equal("Rook", (await _data.StoredAsync(story.StoryId)).FakeFlag?.FlaggedBy.Name);
    }

    [Fact]
    public async Task CharacterWithoutAccessCybersecurityIsRefused()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();

        Assert.Equal(SkillRequired, await RefusalAsync(await _data.ReaderAsync(), story));
    }

    [Theory]
    [InlineData(false, new[] { "mark-read" })]
    [InlineData(true, new[] { "mark-read", "flag-as-fake" })]
    public async Task FlaggingIsOfferedOnlyWithAccessCybersecurity(bool isDefender, string[] expected)
    {
        await _data.StartAsync();
        var story = await OrdinaryStoryAsync();
        var character = isDefender ? await DefenderAsync(level: 1) : await _data.ReaderAsync();

        Assert.Equal(expected, (await _data.DocumentAsync(PathOf(story), character)).ActionNames());
    }

    [Fact]
    public async Task FlaggingIsNotOfferedOnAFlaggedStory()
    {
        var (story, defender) = await FlaggedAsync();

        Assert.Equal(["mark-read"], (await _data.DocumentAsync(PathOf(story), defender)).ActionNames());
    }

    [Fact]
    public async Task EndedStoryCannotBeChecked()
    {
        await _data.StartAsync();
        var defender = await DefenderAsync();
        var story = await _data.EndedAsync(await _data.PlantedAsync());

        Assert.Equal(NotActive, await RefusalAsync(defender, story));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EveryReaderSeesTheMark(bool isStory)
    {
        var (story, _) = await FlaggedAsync();

        Assert.True(await ShowsMarkAsync(isStory ? PathOf(story) : FeedPath, await _data.ReaderAsync(), isStory));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HackerInTheNetworkSeesTheMark(bool isStory)
    {
        var (story, _) = await FlaggedAsync();

        Assert.True(await ShowsMarkAsync(
            isStory ? $"{BreachNewsTestData.NewsPath}/{story.StoryId:D}" : BreachNewsTestData.NewsPath, _data.Hacker, isStory));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnswersToPlayersNameNeitherTheHackerNorTheFlagger(bool isStory)
    {
        var (story, defender) = await FlaggedAsync();
        var reader = await _data.ReaderAsync();
        string[] secrets =
        [
            "Kira", _data.Hacker.Summary.CharacterId.ToString("D"), "Dana", defender.Summary.CharacterId.ToString("D"), "planted"
        ];

        var answer = (await _data.DocumentAsync(isStory ? PathOf(story) : FeedPath, reader)).Root.GetRawText();

        Assert.DoesNotContain(secrets, secret => answer.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlagAndItsRemovalLeaveTheStoryRead(bool isRemoved)
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        var defender = await DefenderAsync();
        await ReadStoryAsync(defender, story);

        await CheckedAsync(defender, story);
        if (isRemoved)
        {
            await RemovedAsync(story.StoryId);
        }

        Assert.Equal(0, await UnreadCountAsync(defender));
    }

    [Fact]
    public async Task EditAfterTheFlagMakesTheStoryUnreadAgain()
    {
        var (story, defender) = await FlaggedAsync();
        await ReadStoryAsync(defender, story);

        await EditTitleAsync(story.StoryId);

        Assert.Equal(1, await UnreadCountAsync(defender));
    }

    [Fact]
    public async Task FlagDoesNotMakeAHackersTextStale()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        await UnlockForHackerAsync(story);
        await CheckedAsync(await DefenderAsync(), story);

        using var changed = await ChangeAsync(story);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangeOfTheTextKeepsTheFlag(bool isByHacker)
    {
        var (story, _) = await FlaggedAsync();
        if (isByHacker)
        {
            await ChangeByHackerAsync(story);
        }
        else
        {
            await EditTitleAsync(story.StoryId);
        }

        var stored = await _data.StoredAsync(story.StoryId);

        Assert.Equal(("All is well", "Dana"), (stored.Title, stored.FakeFlag?.FlaggedBy.Name));
    }

    [Fact]
    public async Task TwoFlagsAtTheSameMomentLeaveOne()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        var first = await DefenderAsync("Dana");
        var second = await DefenderAsync("Rook");
        factory.NextCommit.ArmBeforeSaveOf<NewsStoryFlagged>(() => CheckedAsync(first, story));

        await CheckedAsync(second, story);

        var stored = await _data.StoredAsync(story.StoryId);
        Assert.Equal((story.Version + 1, "Dana"), (stored.Version, stored.FakeFlag?.FlaggedBy.Name));
    }

    [Fact]
    public async Task AdministratorRemovesTheFlag()
    {
        var (story, _) = await FlaggedAsync();

        using var response = await RemoveAsAdministratorAsync(story);

        Assert.Equal((HttpStatusCode.OK, false), (response.StatusCode,
            (await ReadAsync(response)).Root.GetProperty("properties").TryGetProperty("fakeFlag", out _)));
    }

    [Fact]
    public async Task ReaderAccountCannotRemoveTheFlag()
    {
        var (story, _) = await FlaggedAsync();
        using var client = factory.CreateClient();
        await AdministratorAuthenticationFactory.CreateReaderAccountAsync(client,
            await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword));
        var token = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await SendRemovalAsync(client, token, await _data.StoredAsync(story.StoryId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(false, new[] { "edit-news-story", "end-news-story" })]
    [InlineData(true, new[] { "edit-news-story", "end-news-story", "remove-fake-flag" })]
    public async Task RemovalIsOfferedOnlyOnAFlaggedStory(bool isFlagged, string[] expected)
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        if (isFlagged)
        {
            await CheckedAsync(await DefenderAsync(), story);
        }

        using var client = factory.CreateClient();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword);
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            ManagementPath(story), token);

        Assert.Equal(expected, (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task StoryWithoutAFlagHasNoneToRemove()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();

        Assert.Equal(NewsOutcome.ConcurrentChange, await RemovalOutcomeAsync(story));
    }

    [Fact]
    public async Task FlagIsNotRemovedFromAStoryChangedSinceTheAdministratorLooked()
    {
        var (story, _) = await FlaggedAsync();
        var seen = await _data.StoredAsync(story.StoryId);
        await EditTitleAsync(story.StoryId);

        Assert.Equal(NewsOutcome.ConcurrentChange, await RemovalOutcomeAsync(seen));
    }

    [Fact]
    public async Task StoryCanBeFlaggedAgainAfterTheRemoval()
    {
        var (story, defender) = await FlaggedAsync();
        await RemovedAsync(story.StoryId);

        await CheckedAsync(defender, story);

        Assert.NotNull((await _data.StoredAsync(story.StoryId)).FakeFlag);
    }

    [Fact]
    public async Task ListMarksAFlaggedStory()
    {
        await FlaggedAsync();

        Assert.True(Assert.Single(await _data.StoriesAsync()).IsFlaggedAsFake);
    }

    [Theory]
    [InlineData(3, HackingLogEntryKind.StoryFlagged)]
    [InlineData(4, HackingLogEntryKind.StoryNotProvenFake)]
    public async Task LogTellsWhoCheckedWhichStoryAndTheResult(int hackingLevel, HackingLogEntryKind kind)
    {
        await _data.StartAsync(hackingLevel);
        var story = await _data.PlantedAsync();
        await CheckedAsync(await DefenderAsync(level: 3), story);

        var entry = await EntryAsync(kind);

        Assert.Equal((HackingTarget.NewsStory, PlantingTestData.Title, "Dana", 3, true),
            (entry.Target, entry.TargetName, entry.Character?.Name, entry.CharacterLevel, entry.DeviceName is not null));
    }

    [Fact]
    public async Task LogHoldsARepeatedCheckToo()
    {
        await _data.StartAsync(hackingLevel: 4);
        var story = await _data.PlantedAsync();
        var defender = await DefenderAsync(level: 3);
        await CheckedAsync(defender, story);

        await CheckedAsync(defender, story);

        Assert.Equal(2, (await _log.EntriesAsync()).Count(entry => entry.Kind == HackingLogEntryKind.StoryNotProvenFake));
    }

    [Fact]
    public async Task LogTellsWhichAdministratorRemovedTheFlag()
    {
        var (story, _) = await FlaggedAsync();
        using var response = await RemoveAsAdministratorAsync(story);

        var entry = await EntryAsync(HackingLogEntryKind.StoryFlagRemoved);

        Assert.Equal((PlantingTestData.Title, true, true),
            (entry.TargetName, entry.Character is null, entry.AdministratorName is not null));
    }

    private static string PathOf(NewsStoryDetails story) => $"{FeedPath}/{story.StoryId:D}";

    private static string ManagementPath(NewsStoryDetails story) => $"/local/api/v1/news/{story.StoryId:D}";

    /// <summary>A character with Access Cybersecurity, signed in on the breached network.</summary>
    private async Task<SignedInCharacter> DefenderAsync(string name = "Dana", int level = 3) =>
        await _data.Breaches.Characters.SignedInOnAsync(
            await _data.Breaches.Challenges.SkilledAsync(name,
                [GameFlag.AccessCybersecurity, .. Enumerable.Repeat(GameFlag.ImprovesCybersecurity, level - 1)]),
            _data.Network.NetworkId);

    private async Task<NewsStoryDetails> OrdinaryStoryAsync() =>
        await _data.News.CreateAsync(_data.News.Content(_data.Network, await _data.News.CreateCharacterAsync("Mira Sol")));

    /// <summary>A story of Kira that Dana flagged.</summary>
    private async Task<(NewsStoryDetails Story, SignedInCharacter Defender)> FlaggedAsync()
    {
        await _data.StartAsync();
        var story = await _data.PlantedAsync();
        var defender = await DefenderAsync();
        await CheckedAsync(defender, story);
        return (story, defender);
    }

    private Task<HttpResponseMessage> CheckAsync(SignedInCharacter character, NewsStoryDetails story) =>
        _data.Breaches.SendAsync(character, HttpMethod.Post, $"{PathOf(story)}/fake-check");

    private async Task CheckedAsync(SignedInCharacter character, NewsStoryDetails story)
    {
        using var response = await CheckAsync(character, story);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <returns>The status, the headers and the body, without the identifier of the story that was asked about.</returns>
    private async Task<string> AnswerAsync(SignedInCharacter character, NewsStoryDetails story)
    {
        using var response = await CheckAsync(character, story);
        var body = await response.Content.ReadAsStringAsync(Token);
        var headers = response.Headers.Concat(response.Content.Headers)
            .Select(header => $"{header.Key}: {string.Join(',', header.Value)}");
        return string.Join('\n', [$"{response.StatusCode}", .. headers, body])
            .Replace(story.StoryId.ToString("D"), "story", StringComparison.Ordinal);
    }

    private async Task<ErrorSnapshot> RefusalAsync(SignedInCharacter character, NewsStoryDetails story)
    {
        using var response = await CheckAsync(character, story);
        return await ErrorAsync(response);
    }

    private async Task<bool> ShowsMarkAsync(string path, SignedInCharacter character, bool isStory)
    {
        var document = await _data.DocumentAsync(path, character);
        return (isStory ? document.Root : Assert.Single(document.Entities())).GetProperty("properties")
            .GetProperty("isFlaggedAsFake").GetBoolean();
    }

    private async Task<string> FeedTextAsync(SignedInCharacter character, NewsStoryDetails story) =>
        (await _data.DocumentAsync(FeedPath, character)).Root.GetProperty("entities").GetRawText()
        + (await _data.DocumentAsync(PathOf(story), character)).Root.GetRawText();

    private async Task ReadStoryAsync(SignedInCharacter character, NewsStoryDetails story)
    {
        var version = (await _data.DocumentAsync(PathOf(story), character)).Property("version").GetInt64();
        using var response = await _data.Breaches.SendAsync(character, HttpMethod.Post, $"{PathOf(story)}/read", new { version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<int> UnreadCountAsync(SignedInCharacter character) =>
        (await _data.DocumentAsync(FeedPath, character)).Property("unreadCount").GetInt32();

    private async Task EditTitleAsync(Guid storyId)
    {
        var story = await _data.StoredAsync(storyId);
        Assert.Equal(NewsOutcome.Succeeded, (await _data.News.Stories.EditStoryAsync(storyId, story.Version,
            PlantingTestData.ContentOf(story) with { Title = "All is well" }, Token)).Outcome);
    }

    private async Task<NewsOutcome> RemovalOutcomeAsync(NewsStoryDetails story) =>
        (await _data.News.Stories.RemoveFakeFlagAsync(story.StoryId, story.Version, Token)).Outcome;

    private async Task RemovedAsync(Guid storyId) =>
        Assert.Equal(NewsOutcome.Succeeded, await RemovalOutcomeAsync(await _data.StoredAsync(storyId)));

    private async Task<HttpResponseMessage> RemoveAsAdministratorAsync(NewsStoryDetails story)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword);
        return await SendRemovalAsync(client, token, await _data.StoredAsync(story.StoryId));
    }

    private static Task<HttpResponseMessage> SendRemovalAsync(HttpClient client, string token, NewsStoryDetails story) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post,
            $"{ManagementPath(story)}/flag-removal", token, new { version = story.Version });

    private async Task UnlockForHackerAsync(NewsStoryDetails story)
    {
        using var won = await _data.Breaches.Challenges.WinAsync(_data.Hacker,
            await _data.Breaches.Challenges.StartedAsync(_data.Hacker, story.StoryId, target: "newsStory"));
        Assert.Equal(HttpStatusCode.OK, won.StatusCode);
    }

    private async Task ChangeByHackerAsync(NewsStoryDetails story)
    {
        await UnlockForHackerAsync(story);
        using var changed = await ChangeAsync(story);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
    }

    private Task<HttpResponseMessage> ChangeAsync(NewsStoryDetails story) =>
        _data.Breaches.SendAsync(_data.Hacker, HttpMethod.Post, $"{BreachNewsTestData.NewsPath}/{story.StoryId:D}/changes",
            new { requestId = Guid.NewGuid(), version = story.Version, title = "All is well", body = "Stay." });

    private async Task<HackingLogEntry> EntryAsync(HackingLogEntryKind kind) =>
        Assert.Single(await _log.EntriesAsync(), entry => entry.Kind == kind);
}
