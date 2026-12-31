using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>A hacker, Kira, in a breached network, and the news of that network, all written under the name of Mira Sol.</summary>
internal sealed class BreachNewsTestData(AdministratorAuthenticationFactory factory)
{
    public const string NewsPath = $"{BreachTestData.BreachPath}/news";

    public const string Title = "Fleet arrives";

    public const string Body = "The fleet arrives **tonight**.";

    public const string HackedTitle = "Fleet destroyed";

    public const string HackedBody = "Nobody is coming.";

    public BreachTestData Breaches { get; } = new(factory);

    public NewsTestData News { get; } = new(factory);

    public NetworkSummary Network { get; private set; } = null!;

    public SignedInCharacter Hacker { get; private set; } = null!;

    public CharacterSummary Author { get; private set; } = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task StartAsync()
    {
        Network = await Breaches.NetworkAsync(level: 0);
        Hacker = await Breaches.BreachedAsync(Network);
        Author = await News.CreateCharacterAsync("Mira Sol");
    }

    /// <summary>Another hacker in a breach of the same network.</summary>
    public async Task<SignedInCharacter> OtherHackerAsync() =>
        await Breaches.HackingAsync(await Breaches.Challenges.HackerAsync("Vex"), Network);

    /// <param name="startsIn">Minutes from now.</param>
    /// <param name="endsIn">Minutes from now.</param>
    public NewsStoryContent Content(string title = Title, string body = Body, int startsIn = -60, int endsIn = 60,
        int difficulty = 1, NetworkSummary? network = null)
    {
        var now = factory.Clock.GetUtcNow();
        return News.Content(network ?? Network, Author, body) with
        {
            Title = title,
            StartsAt = now.AddMinutes(startsIn),
            EndsAt = now.AddMinutes(endsIn),
            HackingDifficulty = difficulty
        };
    }

    public Task<NewsStoryDetails> StoryAsync(string title = Title, string body = Body, int startsIn = -60, int endsIn = 60,
        int difficulty = 1, NetworkSummary? network = null) =>
        News.CreateAsync(Content(title, body, startsIn, endsIn, difficulty, network));

    public async Task<NewsStoryDetails> UnlockedStoryAsync(string body = Body)
    {
        var story = await StoryAsync(body: body);
        await HackAsync(story);
        return story;
    }

    /// <summary>Wins the challenge of the story.</summary>
    public async Task HackAsync(NewsStoryDetails story, SignedInCharacter? hacker = null)
    {
        var player = hacker ?? Hacker;
        using var response = await Breaches.Challenges.WinAsync(player,
            await Breaches.Challenges.StartedAsync(player, story.StoryId, target: "newsStory"));
        Assert.Equal("succeeded", (await HackingChallengeTestData.SnapshotAsync(response)).Outcome);
    }

    public Task<HttpResponseMessage> StartChallengeAsync(NewsStoryDetails story) =>
        Breaches.Challenges.StartAsync(Hacker, story.StoryId, target: "newsStory");

    public async Task<ErrorSnapshot> ChallengeRefusalAsync(NewsStoryDetails story)
    {
        using var response = await StartChallengeAsync(story);
        return await ErrorAsync(response);
    }

    public static string StoryPath(NewsStoryDetails story) => $"{NewsPath}/{story.StoryId:D}";

    public async Task<SirenDocument> DocumentAsync(string path)
    {
        using var response = await Breaches.SendAsync(Hacker, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<string?[]> HeadlinesAsync() =>
    [
        .. (await DocumentAsync(NewsPath)).Entities()
            .Select(entity => entity.GetProperty("properties").GetProperty("title").GetString())
    ];

    public Task<HttpResponseMessage> SendChangeAsync(NewsStoryDetails story, string? title = HackedTitle,
        string? body = HackedBody, long? version = null, Guid? requestId = null, SignedInCharacter? hacker = null) =>
        Breaches.SendAsync(hacker ?? Hacker, HttpMethod.Post, $"{StoryPath(story)}/changes",
            new { requestId = requestId ?? Guid.NewGuid(), version = version ?? story.Version, title, body });

    /// <returns>The story after the change.</returns>
    public async Task<NewsStoryDetails> ChangedAsync(NewsStoryDetails story, string title = HackedTitle,
        string body = HackedBody, SignedInCharacter? hacker = null)
    {
        using var response = await SendChangeAsync(story, title, body, hacker: hacker);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await StoredAsync(story);
    }

    public async Task<ErrorSnapshot> ChangeRefusalAsync(NewsStoryDetails story, string? title = HackedTitle,
        string? body = HackedBody, long? version = null, Guid? requestId = null, SignedInCharacter? hacker = null)
    {
        using var response = await SendChangeAsync(story, title, body, version, requestId, hacker);
        return await ErrorAsync(response);
    }

    public async Task<NewsStoryDetails> StoredAsync(NewsStoryDetails story) =>
        (await News.Stories.GetStoryAsync(story.StoryId, Token))!;

    /// <summary>An administrator's edit.</summary>
    public async Task<NewsStoryDetails> EditedAsync(NewsStoryDetails story, NewsStoryContent content)
    {
        var edited = await News.Stories.EditStoryAsync(story.StoryId, story.Version, content, Token);
        Assert.Equal(NewsOutcome.Succeeded, edited.Outcome);
        return edited.Value!;
    }

    public Task<HttpStatusCode> PictureStatusAsync(Guid mediaId) =>
        Breaches.StatusAsync(Hacker, $"{BreachTestData.BreachPath}/media/{mediaId:D}/content");
}
