using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>What a hacker reads of the news of a breached network, without any challenge (WEBFORM-14).</summary>
[Collection("BreachNews database")]
public sealed class BreachNewsReadingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Gone = new(HttpStatusCode.NotFound, "errors.breachStoryGone");

    private readonly BreachNewsTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task BreachLinksItsNews() =>
        Assert.Equal(BreachNewsTestData.NewsPath,
            (await _data.DocumentAsync(BreachTestData.BreachPath)).LinkHref(SirenRelations.BreachNews));

    [Fact]
    public async Task OnlyActiveStoriesAreListedLatestStartFirst()
    {
        await _data.StoryAsync("Older", startsIn: -120);
        await _data.StoryAsync("Newer", startsIn: -10);
        await _data.StoryAsync("Scheduled", startsIn: 30);
        await _data.StoryAsync("Expired", startsIn: -120, endsIn: -60);

        Assert.Equal(["Newer", "Older"], await _data.HeadlinesAsync());
    }

    [Fact]
    public async Task StoriesOfOtherNetworksAreNotListed()
    {
        await _data.StoryAsync(network: await _data.Breaches.NetworkAsync(code: "other"));

        Assert.Empty(await _data.HeadlinesAsync());
    }

    [Fact]
    public async Task NewsSaysWhenTheNextStoryChanges()
    {
        await _data.StoryAsync(endsIn: 10);

        Assert.Equal(600, (await _data.DocumentAsync(BreachNewsTestData.NewsPath)).Property("nextChangeInSeconds").GetInt32());
    }

    [Fact]
    public async Task StoryShowsItsDisplayAuthor()
    {
        var story = await _data.StoryAsync();

        Assert.Equal("Mira Sol",
            (await _data.DocumentAsync(BreachNewsTestData.StoryPath(story))).Property("displayAuthor").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AuthorsIdentifierIsNeverTold(bool isUnlocked)
    {
        var story = await _data.StoryAsync();
        if (isUnlocked)
        {
            await _data.HackAsync(story);
        }

        var answers = $"{(await _data.DocumentAsync(BreachNewsTestData.NewsPath)).Root}{(await _data.DocumentAsync(BreachNewsTestData.StoryPath(story))).Root}";

        Assert.DoesNotContain(_data.Author.CharacterId.ToString("D"), answers, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(30, 60)]
    [InlineData(-60, -30)]
    public async Task StoryThatIsNotActiveIsGone(int startsIn, int endsIn)
    {
        var story = await _data.StoryAsync(startsIn: startsIn, endsIn: endsIn);

        Assert.Equal(Gone, await ReadRefusalAsync(story));
    }

    [Fact]
    public async Task StoryOfAnotherNetworkIsGone()
    {
        var story = await _data.StoryAsync(network: await _data.Breaches.NetworkAsync(code: "other"));

        Assert.Equal(Gone, await ReadRefusalAsync(story));
    }

    [Fact]
    public async Task ReadingMarksNothingAsRead()
    {
        var story = await _data.StoryAsync();
        await _data.DocumentAsync(BreachNewsTestData.StoryPath(story));

        var feed = await factory.Services.GetRequiredService<INewsFeedService>()
            .GetFeedAsync(new NewsReader(_data.Hacker.Summary.CharacterId, _data.Network.NetworkId), Token);
        Assert.Equal(1, feed.UnreadCount);
    }

    [Fact]
    public async Task LockedStoryOffersNoChange()
    {
        var story = await _data.StoryAsync();

        Assert.Empty((await _data.DocumentAsync(BreachNewsTestData.StoryPath(story))).ActionNames());
    }

    [Fact]
    public async Task WonChallengeOffersTheChange()
    {
        var story = await _data.UnlockedStoryAsync();

        Assert.Equal(["change-story", "preview-body", "close-request"],
            (await _data.DocumentAsync(BreachNewsTestData.StoryPath(story))).ActionNames());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DifficultyIsToldOnlyWhenTheSettingsShowLevels(bool isShown)
    {
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = isShown });
        var story = await _data.StoryAsync(difficulty: 4);

        var properties = (await _data.DocumentAsync(BreachNewsTestData.StoryPath(story))).Root.GetProperty("properties");

        Assert.Equal(isShown, properties.TryGetProperty("level", out var level) && level.GetInt32() == 4);
    }

    [Theory]
    [InlineData(-60, 60, HttpStatusCode.OK)]
    [InlineData(-60, -30, HttpStatusCode.NotFound)]
    [InlineData(30, 60, HttpStatusCode.NotFound)]
    public async Task PictureIsServedOnlyWhileItsStoryIsActive(int startsIn, int endsIn, HttpStatusCode expected)
    {
        var picture = await _data.News.UploadPictureAsync();
        await _data.StoryAsync(body: NewsTestData.Embed(picture), startsIn: startsIn, endsIn: endsIn);

        Assert.Equal(expected, await _data.PictureStatusAsync(picture.MediaId));
    }

    [Fact]
    public async Task PictureOfAStoryOfAnotherNetworkIsMissing()
    {
        var picture = await _data.News.UploadPictureAsync();
        await _data.StoryAsync(body: NewsTestData.Embed(picture), network: await _data.Breaches.NetworkAsync(code: "other"));

        Assert.Equal(HttpStatusCode.NotFound, await _data.PictureStatusAsync(picture.MediaId));
    }

    private Task<ErrorSnapshot> ReadRefusalAsync(NewsStoryDetails story) =>
        _data.Breaches.RefusalAsync(_data.Hacker, HttpMethod.Get, BreachNewsTestData.StoryPath(story));
}
