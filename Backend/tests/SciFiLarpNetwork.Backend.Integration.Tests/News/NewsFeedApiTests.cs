using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.News;

/// <summary>The news feed of a signed-in character over HTTP (WEBFORM-36).</summary>
[Collection("News database")]
public sealed class NewsFeedApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string FeedPath = "/local/api/v1/device/news";

    private readonly ContactsTestData characters = new(factory);
    private readonly NewsTestData news = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string, string, object?> EveryRequest => new()
    {
        { "GET", "", null },
        { "GET", $"/{Guid.Empty:D}", null },
        { "POST", $"/{Guid.Empty:D}/read", new { version = 1 } }
    };

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SessionLinksTheFeedEvenWithoutAnInbox()
    {
        var kira = await characters.SignedInAsync(inbox: null);

        var session = await DocumentAsync(kira, $"{DevicePath}/character-session");

        Assert.Equal(FeedPath, session.LinkHref(SirenRelations.NewsFeed));
    }

    [Fact]
    public async Task FeedListsOnlyActiveStoriesLatestStartFirst()
    {
        var kira = await characters.SignedInAsync();
        await StoryAsync(kira, "Older", startsIn: -120);
        await StoryAsync(kira, "Newer", startsIn: -10);
        await StoryAsync(kira, "Scheduled", startsIn: 30);
        await StoryAsync(kira, "Expired", startsIn: -120, endsIn: -60);

        Assert.Equal(["Newer", "Older"], Titles(await FeedAsync(kira)));
    }

    [Fact]
    public async Task StoriesWithTheSameStartAreListedHighestIdentifierFirst()
    {
        var kira = await characters.SignedInAsync();
        var startsAt = factory.Clock.GetUtcNow().AddHours(-1);
        var storyIds = new List<string>();
        foreach (var title in new[] { "One", "Two", "Three", "Four", "Five", "Six" })
        {
            var story = await news.CreateAsync(await ContentAsync(kira, title) with { StartsAt = startsAt });
            storyIds.Add(story.StoryId.ToString("D"));
        }

        Assert.Equal(storyIds.OrderDescending(StringComparer.Ordinal), StoryIds(await FeedAsync(kira)));
    }

    [Fact]
    public async Task FeedShowsNoStoryOfAnotherNetwork()
    {
        var kira = await characters.SignedInAsync();
        await StoryOnAnotherNetworkAsync(kira);

        Assert.Empty((await FeedAsync(kira)).Entities());
    }

    [Fact]
    public async Task HeadlineShowsItsDisplayAuthorAndStart()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");

        var headline = Assert.Single((await FeedAsync(kira)).Entities()).GetProperty("properties");

        Assert.Equal(("Kira", story.StartsAtUtc, false),
            (headline.GetProperty("displayAuthor").GetString(), headline.GetProperty("startsAtUtc").GetDateTimeOffset(),
                headline.GetProperty("isRead").GetBoolean()));
    }

    [Fact]
    public async Task StoryShowsItsBodyAsBlocks()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives", body: "The fleet arrives **tonight**.");

        var block = Assert.Single((await DocumentAsync(kira, StoryPath(story))).Property("bodyBlocks").EnumerateArray());

        Assert.Equal(["The fleet arrives ", "tonight", "."],
            block.GetProperty("inlines").EnumerateArray().Select(run => run.GetProperty("text").GetString()));
    }

    [Theory]
    [InlineData(30, 60)]
    [InlineData(-60, -30)]
    public async Task StoryThatIsNotActiveIsNotFound(int startsIn, int endsIn)
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives", startsIn, endsIn);

        using var response = await characters.SendAsync(kira, HttpMethod.Get, StoryPath(story));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StoryOfAnotherNetworkIsNotFound()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryOnAnotherNetworkAsync(kira);

        using var response = await characters.SendAsync(kira, HttpMethod.Get, StoryPath(story));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StoryOfAnotherNetworkCannotBeMarkedRead()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryOnAnotherNetworkAsync(kira);

        using var response = await MarkReadAsync(kira, story);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReadingAStoryTakesItOutOfTheUnreadCount()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await StoryAsync(kira, "Harbour closed");

        await MarkedReadAsync(kira, story);

        Assert.Equal(1, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task ReadingAStoryTwiceChangesNothingMore()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await MarkedReadAsync(kira, story);

        await MarkedReadAsync(kira, story);

        Assert.Equal(0, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task ReadingAStoryLeavesItUnreadForOtherCharacters()
    {
        var kira = await characters.SignedInAsync();
        var vex = await characters.SignedInAsync("Vex", "vex");
        var story = await StoryAsync(kira, "Fleet arrives");

        await MarkedReadAsync(kira, story);

        Assert.Equal(1, await UnreadCountAsync(vex));
    }

    [Fact]
    public async Task EditingAReadStoryMakesItUnreadAgain()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await MarkedReadAsync(kira, story);

        await EditedAsync(kira, story);

        Assert.Equal(1, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task ReadingTheEditedStoryMarksItReadAgain()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await MarkedReadAsync(kira, story);
        var edited = await EditedAsync(kira, story);

        await MarkedReadAsync(kira, edited);

        Assert.Equal(0, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task ReadingAnOldVersionLeavesTheEditedStoryUnread()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await EditedAsync(kira, story);

        await MarkedReadAsync(kira, story);

        Assert.Equal(1, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task ReadOfAnOldVersionSavedLateLeavesTheEditedStoryRead()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await MarkedReadAsync(kira, await EditedAsync(kira, story));

        await SaveReadAsync(kira, story);

        Assert.Equal(0, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task HeadlineCarriesTheVersionOfItsStory()
    {
        var kira = await characters.SignedInAsync();
        var edited = await EditedAsync(kira, await StoryAsync(kira, "Fleet arrives"));

        var headline = Assert.Single((await FeedAsync(kira)).Entities()).GetProperty("properties");

        Assert.Equal(edited.Version, headline.GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task ReadingAVersionThatDoesNotExistYetDoesNotHideALaterEdit()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        await MarkedReadAsync(kira, story with { Version = 99 });

        await EditedAsync(kira, story);

        Assert.Equal(1, await UnreadCountAsync(kira));
    }

    [Fact]
    public async Task TwoDevicesReadingTheSameStoryAtOnceBothSucceed()
    {
        var kira = await characters.SignedInAsync();
        var story = await StoryAsync(kira, "Fleet arrives");
        var reader = new NewsReader(kira.Summary.CharacterId, story.Network.NetworkId);
        var feed = factory.Services.GetRequiredService<INewsFeedService>();

        var results = await factory.Clock.RaceAsync(
            () => feed.MarkReadAsync(reader, story.StoryId, story.Version, Token),
            () => feed.MarkReadAsync(reader, story.StoryId, story.Version, Token));

        Assert.Equal([0, 0], results.Select(result => result?.UnreadCount));
    }

    [Fact]
    public async Task FeedSaysWhenTheNextStoryStarts()
    {
        var kira = await characters.SignedInAsync();
        await StoryAsync(kira, "Active", startsIn: -10, endsIn: 50);
        await StoryAsync(kira, "Scheduled", startsIn: 20, endsIn: 90);

        Assert.InRange((await FeedAsync(kira)).Property("nextChangeInSeconds").GetInt32(), 19 * 60, 20 * 60);
    }

    [Fact]
    public async Task FeedSaysWhenTheNextStoryEnds()
    {
        var kira = await characters.SignedInAsync();
        await StoryAsync(kira, "Active", startsIn: -10, endsIn: 20);
        await StoryAsync(kira, "Scheduled", startsIn: 50, endsIn: 90);

        Assert.InRange((await FeedAsync(kira)).Property("nextChangeInSeconds").GetInt32(), 19 * 60, 20 * 60);
    }

    [Fact]
    public async Task WaitForAStoryWeeksAheadIsAnHour()
    {
        var kira = await characters.SignedInAsync();
        const int inFiveWeeks = 5 * 7 * 24 * 60;
        await StoryAsync(kira, "Scheduled", startsIn: inFiveWeeks, endsIn: inFiveWeeks + 60);

        Assert.Equal(3600, (await FeedAsync(kira)).Property("nextChangeInSeconds").GetInt32());
    }

    [Fact]
    public async Task FeedLeavesTheWaitOutWhenNothingIsComing()
    {
        var kira = await characters.SignedInAsync();
        await StoryAsync(kira, "Expired", startsIn: -120, endsIn: -60);

        Assert.False((await FeedAsync(kira)).Root.GetProperty("properties").TryGetProperty("nextChangeInSeconds", out _));
    }

    [Theory]
    [MemberData(nameof(EveryRequest))]
    public async Task EveryRequestNeedsACharacterSession(string method, string path, object? payload)
    {
        var kira = await characters.SignedInAsync();

        using var response = await characters.SendAsync(kira with { Cookies = kira.Cookies.Split(';')[0] },
            HttpMethod.Parse(method), FeedPath + path, payload);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string StoryPath(NewsStoryDetails story) => $"{FeedPath}/{story.StoryId:D}";

    private static IEnumerable<string?> Titles(SirenDocument feed) =>
        feed.Entities().Select(entity => entity.GetProperty("properties").GetProperty("title").GetString());

    private static IEnumerable<string?> StoryIds(SirenDocument feed) =>
        feed.Entities().Select(entity => entity.GetProperty("properties").GetProperty("storyId").GetString());

    /// <summary>Saves a read as a device does that checked the read mark before another device's read was saved.</summary>
    private async Task SaveReadAsync(SignedInCharacter character, NewsStoryDetails story)
    {
        var characterId = character.Summary.CharacterId;
        var markId = NewsFeedRules.ReadMarkId(characterId, story.StoryId);
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(markId,
            new NewsStoryRead(markId, characterId, story.StoryId, story.Version, factory.Clock.GetUtcNow()));
        await session.SaveChangesAsync(Token);
    }

    private async Task<NewsStoryContent> ContentAsync(SignedInCharacter author, string title, int startsIn = -60,
        int endsIn = 60, string body = "The fleet arrives tonight.")
    {
        var character = await factory.Services.GetRequiredService<ICharacterService>()
            .GetCharacterAsync(author.Summary.CharacterId, Token);
        var now = factory.Clock.GetUtcNow();
        return new NewsStoryContent(character!.Inboxes.Single().NetworkId, author.Summary.CharacterId, title, body,
            now.AddMinutes(startsIn), now.AddMinutes(endsIn), 1);
    }

    /// <summary>A story by the character on its network, with its times in minutes from now.</summary>
    private async Task<NewsStoryDetails> StoryAsync(SignedInCharacter author, string title, int startsIn = -60,
        int endsIn = 60, string body = "The fleet arrives tonight.") =>
        await news.CreateAsync(await ContentAsync(author, title, startsIn, endsIn, body));

    private async Task<NewsStoryDetails> StoryOnAnotherNetworkAsync(SignedInCharacter author) =>
        await news.CreateAsync(news.Content(await news.CreateNetworkAsync(), author.Summary));

    private async Task<NewsStoryDetails> EditedAsync(SignedInCharacter author, NewsStoryDetails story) =>
        (await news.Stories.EditStoryAsync(story.StoryId, story.Version,
            await ContentAsync(author, story.Title, body: "The fleet is late."), Token)).Value!;

    private Task<HttpResponseMessage> MarkReadAsync(SignedInCharacter character, NewsStoryDetails story) =>
        characters.SendAsync(character, HttpMethod.Post, $"{StoryPath(story)}/read", new { version = story.Version });

    private async Task MarkedReadAsync(SignedInCharacter character, NewsStoryDetails story)
    {
        using var response = await MarkReadAsync(character, story);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private Task<SirenDocument> FeedAsync(SignedInCharacter character) => DocumentAsync(character, FeedPath);

    private async Task<int> UnreadCountAsync(SignedInCharacter character) =>
        (await FeedAsync(character)).Property("unreadCount").GetInt32();

    private async Task<SirenDocument> DocumentAsync(SignedInCharacter character, string path)
    {
        using var response = await characters.SendAsync(character, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }
}
