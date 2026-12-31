using System.Net;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Which stories a hacker may change, and what a change may hold (WEBFORM-14).</summary>
[Collection("BreachNews database")]
public sealed class BreachNewsChangeTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Locked = new(HttpStatusCode.Forbidden, "errors.breachStoryLocked");
    private static readonly ErrorSnapshot Gone = new(HttpStatusCode.NotFound, "errors.breachStoryGone");
    private static readonly ErrorSnapshot Changed = new(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice");

    private readonly BreachNewsTestData _data = new(factory);

    public static TheoryData<string, object> ValuesHackersCannotSend => new()
    {
        { "authorId", Guid.NewGuid() },
        { "networkId", Guid.NewGuid() },
        { "startsAt", "2030-01-01T00:00:00Z" },
        { "endsAt", "2030-01-01T00:00:00Z" },
        { "hackingDifficulty", 9 }
    };

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HackedStoryGetsTheNewTitleAndBody()
    {
        var story = await _data.UnlockedStoryAsync();

        var changed = await _data.ChangedAsync(story);

        Assert.Equal((BreachNewsTestData.HackedTitle, BreachNewsTestData.HackedBody), (changed.Title, changed.Body));
    }

    [Fact]
    public async Task HackedStoryKeepsEverythingElse()
    {
        var story = await _data.UnlockedStoryAsync();

        var changed = await _data.ChangedAsync(story);

        Assert.Equal((story.Author, story.Network, story.StartsAtUtc, story.EndsAtUtc, story.HackingDifficulty),
            (changed.Author, changed.Network, changed.StartsAtUtc, changed.EndsAtUtc, changed.HackingDifficulty));
    }

    [Theory]
    [MemberData(nameof(ValuesHackersCannotSend))]
    public async Task ChangeOfAnyOtherValueIsRefused(string name, object value)
    {
        var story = await _data.UnlockedStoryAsync();
        var request = new Dictionary<string, object>
        {
            ["requestId"] = Guid.NewGuid(),
            ["version"] = story.Version,
            ["title"] = BreachNewsTestData.HackedTitle,
            ["body"] = BreachNewsTestData.HackedBody,
            [name] = value
        };

        using var response = await _data.Breaches.SendAsync(_data.Hacker, HttpMethod.Post,
            $"{BreachNewsTestData.StoryPath(story)}/changes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task StoryIsNotChangedWithoutItsChallenge() =>
        Assert.Equal(Locked, await _data.ChangeRefusalAsync(await _data.StoryAsync()));

    [Fact]
    public async Task AnotherStoryNeedsAnotherChallenge()
    {
        await _data.UnlockedStoryAsync();

        Assert.Equal(Locked, await _data.ChangeRefusalAsync(await _data.StoryAsync("Other")));
    }

    [Fact]
    public async Task ChallengeWonInAnEarlierBreachDoesNotCount()
    {
        var story = await _data.UnlockedStoryAsync();
        await _data.Breaches.LeaveAsync(_data.Hacker);
        var again = await _data.Breaches.IdentifiedAsync(_data.Hacker, _data.Network);

        Assert.Equal(Locked, await _data.ChangeRefusalAsync(story, hacker: again));
    }

    [Fact]
    public async Task ChallengeWonByAnotherHackerDoesNotCount()
    {
        var story = await _data.UnlockedStoryAsync();

        Assert.Equal(Locked, await _data.ChangeRefusalAsync(story, hacker: await _data.OtherHackerAsync()));
    }

    [Fact]
    public async Task OneChallengeAllowsMoreThanOneChange()
    {
        var changed = await _data.ChangedAsync(await _data.UnlockedStoryAsync());

        Assert.Equal("Again", (await _data.ChangedAsync(changed, title: "Again")).Title);
    }

    [Fact]
    public async Task StoryMadeHarderIsLockedAgain()
    {
        var story = await _data.UnlockedStoryAsync();
        var harder = await _data.EditedAsync(story, _data.Content(difficulty: 2));

        Assert.Equal(Locked, await _data.ChangeRefusalAsync(harder));
    }

    [Fact]
    public async Task StoryMadeEasierStaysOpen()
    {
        var story = await _data.StoryAsync(difficulty: 2);
        await _data.HackAsync(story);
        var easier = await _data.EditedAsync(story, _data.Content(difficulty: 1));

        Assert.Equal(BreachNewsTestData.HackedTitle, (await _data.ChangedAsync(easier)).Title);
    }

    [Theory]
    [InlineData(30, 60)]
    [InlineData(-60, -30)]
    public async Task StoryThatIsNotActiveHasNoChallenge(int startsIn, int endsIn)
    {
        var story = await _data.StoryAsync(startsIn: startsIn, endsIn: endsIn);

        Assert.Equal(HttpStatusCode.NotFound, (await _data.ChallengeRefusalAsync(story)).Status);
    }

    [Fact]
    public async Task StoryOfAnotherNetworkHasNoChallenge()
    {
        var story = await _data.StoryAsync(network: await _data.Breaches.NetworkAsync(code: "other"));

        Assert.Equal(HttpStatusCode.NotFound, (await _data.ChallengeRefusalAsync(story)).Status);
    }

    [Fact]
    public async Task FailureDoesNotDelayTheChallengeOfAnotherStory()
    {
        var failed = await _data.StoryAsync();
        var other = await _data.StoryAsync("Other");
        using var gaveUp = await _data.Breaches.Challenges.GiveUpAsync(_data.Hacker,
            await _data.Breaches.Challenges.StartedAsync(_data.Hacker, failed.StoryId, target: "newsStory"));

        using var response = await _data.StartChallengeAsync(other);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task EndedStoryCannotBeChanged()
    {
        var story = await _data.UnlockedStoryAsync();
        var ended = await _data.EditedAsync(story, _data.Content(endsIn: -1));

        Assert.Equal(Gone, await _data.ChangeRefusalAsync(ended));
    }

    [Theory]
    [InlineData(" ", BreachNewsTestData.HackedBody, "errors.invalidNewsTitle")]
    [InlineData(null, BreachNewsTestData.HackedBody, "errors.invalidNewsTitle")]
    [InlineData(BreachNewsTestData.HackedTitle, " ", "errors.invalidNewsBody")]
    [InlineData(BreachNewsTestData.HackedTitle, null, "errors.invalidNewsBody")]
    [InlineData(BreachNewsTestData.HackedTitle, "![Map](https://example.org/map.png)", "errors.playerMediaNotAllowed")]
    public async Task InvalidTextIsRefused(string? title, string? body, string expected)
    {
        var story = await _data.UnlockedStoryAsync();

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, expected),
            await _data.ChangeRefusalAsync(story, title, body));
    }

    [Fact]
    public async Task LibraryPictureThatIsNotInTheStoryIsRefused()
    {
        var picture = await _data.News.UploadPictureAsync();
        var story = await _data.UnlockedStoryAsync();

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.playerMediaNotAllowed"),
            await _data.ChangeRefusalAsync(story, body: NewsTestData.Embed(picture)));
    }

    [Fact]
    public async Task PictureOfTheStoryMayStay()
    {
        var picture = await _data.News.UploadPictureAsync();
        var story = await _data.UnlockedStoryAsync(NewsTestData.Embed(picture));

        var changed = await _data.ChangedAsync(story, body: $"Look: {NewsTestData.Embed(picture)}");

        Assert.Equal([picture.MediaId], changed.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task ChangeOfAVersionThatIsNoLongerCurrentIsRefused()
    {
        var story = await _data.UnlockedStoryAsync();
        await _data.EditedAsync(story, _data.Content(title: "Fleet delayed"));

        Assert.Equal(Changed, await _data.ChangeRefusalAsync(story));
    }

    [Fact]
    public async Task EditSavedAtTheSameMomentIsNotOverwritten()
    {
        var story = await _data.UnlockedStoryAsync();
        factory.NextCommit.ArmBeforeSaveOf<NewsStoryHacked>(() => OutsideTheRequestAsync(() =>
            _data.EditedAsync(story, _data.Content(title: "Fleet delayed"))));

        Assert.Equal(Changed, await _data.ChangeRefusalAsync(story));
    }

    [Fact]
    public async Task ChangeSavedAtTheSameMomentAsAnEditIsNotOverwritten()
    {
        var story = await _data.UnlockedStoryAsync();
        factory.NextCommit.ArmBeforeSaveOf<NewsStoryEdited>(() => _data.ChangedAsync(story));

        var edited = await _data.News.Stories.EditStoryAsync(story.StoryId, story.Version, _data.Content(title: "Fleet delayed"),
            TestContext.Current.CancellationToken);

        Assert.Equal(NewsOutcome.ConcurrentChange, edited.Outcome);
    }

    [Fact]
    public async Task ChangeSavedAtTheSameMomentAsThatOfAnotherHackerIsRefused()
    {
        var other = await _data.OtherHackerAsync();
        var story = await _data.UnlockedStoryAsync();
        await _data.HackAsync(story, other);
        factory.NextCommit.ArmBeforeSaveOf<NewsStoryHacked>(() => _data.ChangedAsync(story, title: "First", hacker: other));

        Assert.Equal(Changed, await _data.ChangeRefusalAsync(story));
    }

    [Fact]
    public async Task ChangeMadeWhileTheBreachEndsIsRefused()
    {
        var story = await _data.UnlockedStoryAsync();
        factory.NextCommit.ArmBeforeSaveOf<BreachStoryChanged>(() => _data.Breaches.LeaveAsync(_data.Hacker));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _data.ChangeRefusalAsync(story)).Status);
    }

    [Fact]
    public async Task ChangeSentAgainIsMadeOnce()
    {
        var story = await _data.UnlockedStoryAsync();
        var requestId = Guid.NewGuid();
        using var first = await _data.SendChangeAsync(story, requestId: requestId);
        using var second = await _data.SendChangeAsync(story, requestId: requestId);

        Assert.Equal((HttpStatusCode.OK, story.Version + 1),
            (second.StatusCode, (await ReadAsync(second)).Property("version").GetInt64()));
    }

    [Fact]
    public async Task RequestIdOfAnotherChangeIsRefused()
    {
        var story = await _data.UnlockedStoryAsync();
        var requestId = Guid.NewGuid();
        using var first = await _data.SendChangeAsync(story, requestId: requestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"),
            await _data.ChangeRefusalAsync(story, title: "Other", requestId: requestId));
    }

    [Fact]
    public async Task ClosedRequestIsNeverCarriedOut()
    {
        var story = await _data.UnlockedStoryAsync();
        var requestId = Guid.NewGuid();
        using var closed = await CloseAsync(requestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"),
            await _data.ChangeRefusalAsync(story, requestId: requestId));
    }

    [Fact]
    public async Task ClosingARequestThatWasCarriedOutTellsSo()
    {
        var story = await _data.UnlockedStoryAsync();
        var requestId = Guid.NewGuid();
        using var changed = await _data.SendChangeAsync(story, requestId: requestId);

        using var closed = await CloseAsync(requestId);

        Assert.True((await ReadAsync(closed)).Property("succeeded").GetBoolean());
    }

    [Fact]
    public async Task UnchangedTextSavesNoNewVersion()
    {
        var story = await _data.UnlockedStoryAsync();

        Assert.Equal(story.Version, (await _data.ChangedAsync(story, story.Title, story.Body)).Version);
    }

    [Fact]
    public async Task PreviewShowsTheTextBeingWritten()
    {
        var story = await _data.UnlockedStoryAsync();

        using var response = await PreviewAsync(story, "All is **lost**.");

        Assert.Single((await ReadAsync(response)).Property("blocks").EnumerateArray());
    }

    [Fact]
    public async Task PreviewShowsNoPictureThatIsNotInTheStory()
    {
        var picture = await _data.News.UploadPictureAsync();
        var story = await _data.UnlockedStoryAsync();

        using var response = await PreviewAsync(story, NewsTestData.Embed(picture));

        Assert.Equal("errors.playerMediaNotAllowed", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task LockedStoryHasNoPreview()
    {
        using var response = await PreviewAsync(await _data.StoryAsync(), "All is lost.");

        Assert.Equal(Locked, await ErrorAsync(response));
    }

    /// <summary>Runs an administrator's command without the hacker's HTTP request around it, whose actor it would need.</summary>
    private static Task OutsideTheRequestAsync(Func<Task> command)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(command);
        }
    }

    private Task<HttpResponseMessage> CloseAsync(Guid requestId) =>
        _data.Breaches.SendAsync(_data.Hacker, HttpMethod.Post, $"{BreachNewsTestData.NewsPath}/closed-requests",
            new { requestId });

    private Task<HttpResponseMessage> PreviewAsync(NewsStoryDetails story, string body) =>
        _data.Breaches.SendAsync(_data.Hacker, HttpMethod.Post, $"{BreachNewsTestData.StoryPath(story)}/body-preview",
            new { body });
}
