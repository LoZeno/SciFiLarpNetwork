using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>A hacker, Kira, in a breached network, who can reach the minimum planting level (SPEC-56).</summary>
internal sealed class PlantingTestData(AdministratorAuthenticationFactory factory)
{
    public const string PlantingPath = $"{BreachNewsTestData.NewsPath}/planting";

    public const string Title = "Reactor leaks";

    public const string Body = "Leave the station **now**.";

    public const string Byline = "Admiral Holt";

    public BreachTestData Breaches { get; } = new(factory);

    public NewsTestData News { get; } = new(factory);

    public NetworkSummary Network { get; private set; } = null!;

    public SignedInCharacter Hacker { get; private set; } = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task StartAsync(int hackingLevel = 3, int networkLevel = 0)
    {
        Network = await Breaches.NetworkAsync(networkLevel);
        Hacker = await BreachedAsync("Kira", hackingLevel);
    }

    /// <summary>A hacker in a breach of the network.</summary>
    public async Task<SignedInCharacter> BreachedAsync(string name, int hackingLevel = 3)
    {
        var hacker = await Breaches.HackingAsync(await Breaches.Challenges.SkilledAsync(name,
            [GameFlag.AccessHacking, .. Enumerable.Repeat(GameFlag.ImprovesHacking, hackingLevel - 1)]), Network);
        if (Network.ProtectionLevel > 0)
        {
            await Breaches.WinAsync(hacker, Network);
        }

        return hacker;
    }

    /// <summary>Lets the hacker in again, on the same device.</summary>
    public async Task BreachAgainAsync()
    {
        await Breaches.LeaveAsync(Hacker);
        Hacker = await Breaches.IdentifiedAsync(Hacker, Network);
    }

    public Task<HttpResponseMessage> StartChallengeAsync(Guid? targetId = null, string? plugCode = null) =>
        Breaches.Challenges.StartAsync(Hacker, targetId ?? Network.NetworkId, plugCode, target: "plantedStory");

    public async Task<ErrorSnapshot> ChallengeRefusalAsync(Guid? targetId = null, string? plugCode = null)
    {
        using var response = await StartChallengeAsync(targetId, plugCode);
        return await ErrorAsync(response);
    }

    public Task<ChallengeSnapshot> StartedAsync(SignedInCharacter? hacker = null) =>
        Breaches.Challenges.StartedAsync(hacker ?? Hacker, Network.NetworkId, target: "plantedStory");

    /// <summary>Wins the challenge of the news service.</summary>
    public async Task UnlockAsync(SignedInCharacter? hacker = null)
    {
        using var response = await Breaches.Challenges.WinAsync(hacker ?? Hacker, await StartedAsync(hacker));
        Assert.Equal("succeeded", (await HackingChallengeTestData.SnapshotAsync(response)).Outcome);
    }

    public Task<HttpResponseMessage> SendAsync(string? title = Title, string? body = Body, string? byline = Byline,
        Guid? requestId = null, SignedInCharacter? hacker = null) =>
        Breaches.SendAsync(hacker ?? Hacker, HttpMethod.Post, $"{PlantingPath}/stories",
            new { requestId = requestId ?? Guid.NewGuid(), title, body, byline });

    public async Task<ErrorSnapshot> RefusalAsync(string? title = Title, string? body = Body, string? byline = Byline,
        Guid? requestId = null, SignedInCharacter? hacker = null)
    {
        using var response = await SendAsync(title, body, byline, requestId, hacker);
        return await ErrorAsync(response);
    }

    /// <summary>Saves a story with the challenge already won.</summary>
    public async Task<NewsStoryDetails> SavedAsync(string title = Title, string body = Body, string byline = Byline,
        SignedInCharacter? hacker = null)
    {
        using var response = await SendAsync(title, body, byline, hacker: hacker);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await StoredAsync((await ReadAsync(response)).Property("storyId").GetGuid());
    }

    /// <summary>Wins the challenge and saves a story.</summary>
    public async Task<NewsStoryDetails> PlantedAsync(string title = Title, string body = Body, string byline = Byline,
        SignedInCharacter? hacker = null)
    {
        await UnlockAsync(hacker);
        return await SavedAsync(title, body, byline, hacker);
    }

    public async Task<NewsStoryDetails> StoredAsync(Guid storyId) => (await News.Stories.GetStoryAsync(storyId, Token))!;

    public async Task<IReadOnlyList<NewsStorySummary>> StoriesAsync() =>
        (await News.Stories.GetStoriesAsync(new NewsStoryQuery(Network.NetworkId, null, 1), Token)).Items;

    /// <summary>An administrator takes the story offline.</summary>
    public async Task<NewsStoryDetails> EndedAsync(NewsStoryDetails story)
    {
        var ended = await News.Stories.EndPlantedStoryAsync(story.StoryId, story.Version, Token);
        Assert.Equal(NewsOutcome.Succeeded, ended.Outcome);
        return ended.Value!;
    }

    /// <summary>What an administrator's edit sends when it changes nothing.</summary>
    public static NewsStoryContent ContentOf(NewsStoryDetails story) =>
        new(story.Network.NetworkId, story.Author.CharacterId, story.Title, story.Body, story.StartsAtUtc, story.EndsAtUtc,
            story.HackingDifficulty, story.Byline);

    public async Task<SirenDocument> DocumentAsync(string path, SignedInCharacter? character = null)
    {
        using var response = await Breaches.SendAsync(character ?? Hacker, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <summary>A character with this cybersecurity level, signed in on the breached network (SPEC-71).</summary>
    public async Task<SignedInCharacter> DefenderAsync(string name = "Dana", int level = 3) =>
        await Breaches.Characters.SignedInOnAsync(
            await Breaches.Challenges.SkilledAsync(name,
                [GameFlag.AccessCybersecurity, .. Enumerable.Repeat(GameFlag.ImprovesCybersecurity, level - 1)]),
            Network.NetworkId);

    public Task<HttpResponseMessage> CheckAsync(SignedInCharacter character, Guid storyId) =>
        Breaches.SendAsync(character, HttpMethod.Post, $"{DevicePath}/news/{storyId:D}/fake-check");

    /// <summary>A player signed in on the breached network.</summary>
    public async Task<SignedInCharacter> ReaderAsync() =>
        await Breaches.Characters.SignedInOnAsync(await Breaches.Characters.SignedInAsync("Ada", inbox: null),
            Network.NetworkId);
}
