using System.Net;
using System.Text.RegularExpressions;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>What game masters see of a story that hackers changed, how they put it back, and what players never see (WEBFORM-14).</summary>
[Collection("BreachNews database")]
public sealed class HackedNewsMarkTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    /// <summary>Of the administrator that the first signed-in character is made with.</summary>
    private const string AdministratorPassword = "local-admin-password-1";

    private readonly BreachNewsTestData _data = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ChangedStoryIsMarkedInTheList()
    {
        await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        var page = await _data.News.Stories.GetStoriesAsync(new NewsStoryQuery(_data.Network.NetworkId, null, 1), Token);

        Assert.True(Assert.Single(page.Items).IsChangedByHacker);
    }

    [Fact]
    public async Task ChangedStoryNamesItsHackerAsTheOneWhoSavedIt()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        Assert.Equal("Kira", changed.SavedBy);
    }

    [Fact]
    public async Task MarkKeepsTheTextFromBeforeTheFirstChange()
    {
        var once = await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        var twice = await _data.ChangedAsync(once, "Again", "And again.");

        Assert.Equal((BreachNewsTestData.Title, BreachNewsTestData.Body), (twice.Hack!.EarlierTitle, twice.Hack.EarlierBody));
    }

    [Fact]
    public async Task MarkNamesEachHackerOnceLatestFirst()
    {
        var other = await _data.OtherHackerAsync();
        var story = await _data.UnlockedStoryAsync();
        await _data.HackAsync(story, other);
        var first = await _data.ChangedAsync(story, "One");
        var second = await _data.ChangedAsync(first, "Two", hacker: other);

        var third = await _data.ChangedAsync(second, "Three");

        Assert.Equal(["Kira", "Vex"], third.Hack!.Changes.Select(change => change.Hacker.Name));
    }

    [Fact]
    public async Task PuttingBackAfterTwoChangesBringsTheFirstTextBack()
    {
        var once = await _data.ChangedAsync(await _data.UnlockedStoryAsync());
        var twice = await _data.ChangedAsync(once, "Again", "And again.");

        var restored = await RestoredAsync(twice);

        Assert.Equal((BreachNewsTestData.Title, BreachNewsTestData.Body), (restored.Title, restored.Body));
    }

    [Fact]
    public async Task PuttingBackClearsTheMark()
    {
        var restored = await RestoredAsync(await _data.ChangedAsync(await _data.UnlockedStoryAsync()));

        Assert.Null(restored.Hack);
    }

    [Fact]
    public async Task StoryWithoutTheMarkCannotBePutBack()
    {
        var story = await _data.StoryAsync();

        Assert.Equal(NewsOutcome.ConcurrentChange, (await RestoreAsync(story)).Outcome);
    }

    [Fact]
    public async Task ChangeMadeSinceTheAdministratorLookedIsNotPutBackUnseen()
    {
        var seen = await _data.ChangedAsync(await _data.UnlockedStoryAsync());
        await _data.ChangedAsync(seen, "Again");

        Assert.Equal(NewsOutcome.ConcurrentChange, (await RestoreAsync(seen)).Outcome);
    }

    [Fact]
    public async Task UnknownStoryCannotBePutBack() =>
        Assert.Equal(NewsOutcome.NotFound, (await _data.News.Stories.RestoreStoryAsync(Guid.NewGuid(), 1, Token)).Outcome);

    [Fact]
    public async Task EditOfOnlyTheEndTimeKeepsTheMarkAndTheEarlierText()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        var edited = await _data.EditedAsync(changed, _data.Content(changed.Title, changed.Body, endsIn: 120));

        Assert.Equal(BreachNewsTestData.Body, edited.Hack?.EarlierBody);
    }

    [Theory]
    [InlineData(BreachNewsTestData.HackedTitle, "Written again.")]
    [InlineData("Written again", BreachNewsTestData.HackedBody)]
    public async Task EditOfTheTextClearsTheMark(string title, string body)
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        var edited = await _data.EditedAsync(changed, _data.Content(title, body));

        Assert.Null(edited.Hack);
    }

    [Fact]
    public async Task PictureTheHackerTookOutCannotBeRemoved()
    {
        var (_, pictureId) = await ChangedWithoutItsPictureAsync();

        Assert.Equal(MediaOutcome.InUse, await _data.News.Media.RemoveMediaAsync(pictureId, Token));
    }

    [Fact]
    public async Task PictureTheHackerTookOutIsAmongTheMediaOfTheStory()
    {
        var (changed, pictureId) = await ChangedWithoutItsPictureAsync();

        Assert.Equal([pictureId], changed.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task PuttingBackBringsThePictureBack()
    {
        var (changed, pictureId) = await ChangedWithoutItsPictureAsync();
        await RestoredAsync(changed);

        Assert.Equal(HttpStatusCode.OK, await _data.PictureStatusAsync(pictureId));
    }

    [Fact]
    public async Task PictureNothingUsesCanBeRemovedOnceTheMarkIsCleared()
    {
        var (changed, pictureId) = await ChangedWithoutItsPictureAsync();
        await _data.EditedAsync(changed, _data.Content(body: "Written again."));

        Assert.Equal(MediaOutcome.Succeeded, await _data.News.Media.RemoveMediaAsync(pictureId, Token));
    }

    [Fact]
    public async Task LogTellsWhoChangedWhichStory()
    {
        await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        var entry = await EntryAsync(HackingLogEntryKind.StoryChanged);

        Assert.Equal((HackingTarget.NewsStory, "Fleet arrives → Fleet destroyed", "Kira"),
            (entry.Target, entry.TargetName, entry.Character?.Name));
    }

    [Fact]
    public async Task LogNamesAStoryThatKeptItsTitleOnce()
    {
        await _data.ChangedAsync(await _data.UnlockedStoryAsync(), title: BreachNewsTestData.Title);

        Assert.Equal(BreachNewsTestData.Title, (await EntryAsync(HackingLogEntryKind.StoryChanged)).TargetName);
    }

    [Fact]
    public async Task LogTellsWhichStoryWasOpened()
    {
        await _data.HackAsync(await _data.StoryAsync(difficulty: 2));

        var entry = await EntryAsync(HackingLogEntryKind.TargetOpened);

        Assert.Equal((HackingTarget.NewsStory, BreachNewsTestData.Title, 2),
            (entry.Target, entry.TargetName, entry.Difficulty));
    }

    [Fact]
    public async Task LogTellsWhichStoryWasPutBack()
    {
        await RestoredAsync(await _data.ChangedAsync(await _data.UnlockedStoryAsync()));

        Assert.Equal("Fleet destroyed → Fleet arrives", (await EntryAsync(HackingLogEntryKind.StoryPutBack)).TargetName);
    }

    [Fact]
    public async Task LogHoldsNoText()
    {
        await RestoredAsync(await _data.ChangedAsync(await _data.UnlockedStoryAsync()));

        await _log.AssertHoldsNoneOfAsync(BreachNewsTestData.Body, BreachNewsTestData.HackedBody);
    }

    [Fact]
    public async Task AdministratorCanPutTheTextBack()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());
        using var client = factory.CreateClient();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword);

        using var response = await SendRestorationAsync(client, token, changed);

        Assert.Equal(BreachNewsTestData.Title, (await ReadAsync(response)).Property("title").GetString());
    }

    [Theory]
    [InlineData(false, new[] { "edit-news-story" })]
    [InlineData(true, new[] { "edit-news-story", "restore-news-story" })]
    public async Task PuttingBackIsOfferedOnlyForAMarkedStory(bool isChanged, string[] expected)
    {
        var story = await _data.UnlockedStoryAsync();
        if (isChanged)
        {
            await _data.ChangedAsync(story);
        }

        using var client = factory.CreateClient();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword);

        Assert.Equal(expected, (await AdministratorsStoryAsync(client, token, story)).ActionNames());
    }

    [Fact]
    public async Task ReaderSeesTheMark()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        var hack = (await AdministratorsStoryAsync(client, token, changed)).Property("hack");

        Assert.Equal(BreachNewsTestData.Title, hack.GetProperty("earlierTitle").GetString());
    }

    [Fact]
    public async Task ReaderIsNotOfferedToPutTheTextBack()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        Assert.Empty((await AdministratorsStoryAsync(client, token, changed)).ActionNames());
    }

    [Fact]
    public async Task ReaderCannotPutTheTextBack()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await SendRestorationAsync(client, token, changed);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlayersReadTheChangedStory()
    {
        var (reader, story) = await ReaderOfAChangedStoryAsync();

        Assert.Equal(BreachNewsTestData.HackedTitle,
            (await PlayersAsync(reader, $"/{story.StoryId:D}")).Property("title").GetString());
    }

    [Fact]
    public async Task ChangedStoryIsUnreadAgain()
    {
        var (reader, story) = await ReaderOfAChangedStoryAsync();

        Assert.False((await PlayersAsync(reader, $"/{story.StoryId:D}")).Property("isRead").GetBoolean());
    }

    /// <remarks>An administrator's edit is the comparison: nothing may be in one answer that is not in the other.</remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PlayersAreToldNothingOfTheChange(bool isStory)
    {
        var (reader, story) = await ReaderOfAChangedStoryAsync();
        var path = isStory ? $"/{story.StoryId:D}" : "";
        var hacked = (await PlayersAsync(reader, path)).Root.GetRawText();

        await _data.EditedAsync(await RestoredAsync(await _data.StoredAsync(story)),
            _data.Content(BreachNewsTestData.HackedTitle, BreachNewsTestData.HackedBody) with
            {
                StartsAt = story.StartsAtUtc,
                EndsAt = story.EndsAtUtc
            });
        var edited = (await PlayersAsync(reader, path)).Root.GetRawText();

        Assert.Equal(WithoutNumbers(edited), WithoutNumbers(hacked));
    }

    /// <summary>The version and the seconds until the next change differ between any two moments.</summary>
    private static string WithoutNumbers(string json) =>
        Regex.Replace(json, "\"(version|nextChangeInSeconds)\":\\d+", "\"$1\":0", RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>A player of the breached network who read the story before the hacker changed it.</summary>
    private async Task<(SignedInCharacter Reader, NewsStoryDetails Story)> ReaderOfAChangedStoryAsync()
    {
        var story = await _data.UnlockedStoryAsync();
        var characters = _data.Breaches.Characters;
        var reader = await characters.SignedInOnAsync(await characters.SignedInAsync("Ada", inbox: null),
            _data.Network.NetworkId);
        using var read = await _data.Breaches.SendAsync(reader, HttpMethod.Post,
            $"{DevicePath}/news/{story.StoryId:D}/read", new { version = story.Version });
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        return (reader, await _data.ChangedAsync(story));
    }

    private async Task<SirenDocument> PlayersAsync(SignedInCharacter reader, string path)
    {
        using var response = await _data.Breaches.SendAsync(reader, HttpMethod.Get, $"{DevicePath}/news{path}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<(NewsStoryDetails Changed, Guid PictureId)> ChangedWithoutItsPictureAsync()
    {
        var picture = await _data.News.UploadPictureAsync();
        var story = await _data.UnlockedStoryAsync(NewsTestData.Embed(picture));
        return (await _data.ChangedAsync(story), picture.MediaId);
    }

    private Task<NewsResult<NewsStoryDetails>> RestoreAsync(NewsStoryDetails story) =>
        _data.News.Stories.RestoreStoryAsync(story.StoryId, story.Version, Token);

    private async Task<NewsStoryDetails> RestoredAsync(NewsStoryDetails story)
    {
        var restored = await RestoreAsync(story);
        Assert.Equal(NewsOutcome.Succeeded, restored.Outcome);
        return restored.Value!;
    }

    private async Task<HackingLogEntry> EntryAsync(HackingLogEntryKind kind) =>
        Assert.Single(await _log.EntriesAsync(), entry => entry.Kind == kind && entry.Target == HackingTarget.NewsStory);

    private static async Task<string> ReaderTokenAsync(HttpClient client)
    {
        await AdministratorAuthenticationFactory.CreateReaderAccountAsync(client,
            await AdministratorAuthenticationFactory.SignInAsync(client, AdministratorPassword));
        return await AdministratorAuthenticationFactory.SignInReaderAsync(client);
    }

    private static async Task<SirenDocument> AdministratorsStoryAsync(HttpClient client, string token, NewsStoryDetails story)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"/local/api/v1/news/{story.StoryId:D}", token);
        return await ReadAsync(response);
    }

    private static Task<HttpResponseMessage> SendRestorationAsync(HttpClient client, string token, NewsStoryDetails story) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post,
            $"/local/api/v1/news/{story.StoryId:D}/restoration", token, new { version = story.Version });
}
