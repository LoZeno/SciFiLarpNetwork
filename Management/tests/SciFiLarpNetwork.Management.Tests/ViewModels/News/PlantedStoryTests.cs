using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.ViewModels.News;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.News;

/// <summary>A false story that a hacker planted on a breached network (SPEC-56).</summary>
public sealed class PlantedStoryTests
{
    private const string Title = "Dock closed";
    private static readonly DateTimeOffset Now = FakeNewsApi.Now;

    /// <summary>An enabled one, and a disabled one that the editor does not offer.</summary>
    public static TheoryData<Guid> OtherNetworks => [FakeNewsApi.OuterId, FakeNewsApi.OldId];

    [Theory]
    [InlineData("en", "Planted")]
    [InlineData("it", "Falsa")]
    public async Task ListMarksTheStory(string locale, string mark)
    {
        var screen = await NewsScreens.OpenAsync(ApiWithPlantedStory(), locale: locale);

        Assert.EndsWith($" · {mark}", screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListShowsBothMarksOfAStoryThatWasAlsoChanged()
    {
        var api = ApiWithPlantedStory();
        api.Stories[0] = api.Stories[0] with { Hack = new FakeHack("Dock open", "Come in.", FakeNewsApi.OdoId, Now) };

        var screen = await NewsScreens.OpenAsync(api);

        Assert.EndsWith(" · Planted · Changed by a hacker", screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListNamesTheBylineAndTheRealAuthor()
    {
        var screen = await NewsScreens.OpenAsync(ApiWithPlantedStory());

        Assert.Contains("Port Authority (#2 Odo)", screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DetailsNameTheBylineAndTheRealAuthor()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory());

        Assert.Contains("Port Authority (#2 Odo)", screen.DetailAuthor, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DetailsSayWhoPlantedItAndWhen()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory());

        Assert.Equal($"Planted by #2 Odo on {Now.AddHours(-1).DateTime:g}", screen.DetailPlantedBy);
    }

    [Fact]
    public async Task DetailsMarkTheStory()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory());

        Assert.Equal("Planted", screen.HackMarks);
    }

    [Fact]
    public async Task DetailsSayWhichChallengeWasWon()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory());

        Assert.Equal("Challenge won at difficulty 7, with hacking level 5", screen.DetailPlantingChallenge);
    }

    [Fact]
    public async Task OtherStoriesAreNotPlanted()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithOwnStory());

        Assert.Equal((false, false), (screen.IsPlanted, screen.OffersEndNow));
    }

    [Theory]
    [InlineData("en", "“Dock closed” is offline.")]
    [InlineData("it", "“Dock closed” non è più in rete.")]
    public async Task EndingItIsConfirmed(string locale, string message)
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory(), locale: locale);

        await screen.EndNowCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task EndingItSendsTheVersionShown()
    {
        var api = ApiWithPlantedStory();
        var screen = await OpenPlantedStoryAsync(api);

        await screen.EndNowCommand.ExecuteAsync();

        Assert.Equal(new FakeNewsApi.Submission("end-news-story", """{"version":1}"""), api.Submissions.Single());
    }

    [Fact]
    public async Task EndedStoryIsShownAsExpiredAndCannotEndAgain()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory());

        await screen.EndNowCommand.ExecuteAsync();

        Assert.Equal(("Expired", false), (screen.DetailStatus, screen.EndNowCommand.CanExecute(null)));
    }

    [Fact]
    public async Task NothingEndsWithoutConfirmation()
    {
        var api = ApiWithPlantedStory();
        var screen = await OpenPlantedStoryAsync(api, new FakeNewsDialogs { ConfirmResult = false });

        await screen.EndNowCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task StoryChangedMeanwhileIsShownAgainInsteadOfEnding()
    {
        var api = ApiWithPlantedStory();
        var screen = await OpenPlantedStoryAsync(api);
        api.Stories[0] = api.Stories[0] with { Title = "Dock open", Version = 2 };
        api.Failures["end-news-story"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);

        await screen.EndNowCommand.ExecuteAsync();

        Assert.Equal(("Dock open", "The story changed meanwhile. It is now shown as it is."),
            (screen.DetailTitle, screen.StatusMessage));
    }

    [Fact]
    public async Task ReaderSeesTheMarkButCannotEndIt()
    {
        var screen = await OpenPlantedStoryAsync(ApiWithPlantedStory(canWrite: false));

        Assert.Equal((true, false), (screen.IsPlanted, screen.OffersEndNow));
    }

    [Fact]
    public async Task EditSendsTheChangedByline()
    {
        var api = ApiWithPlantedStory();

        await EditAsync(api, editor => editor.Byline = "Harbour Watch");

        Assert.Equal("Harbour Watch", SentByline(api).GetString());
    }

    [Fact]
    public async Task EditOfAnotherStorySendsNoByline()
    {
        var api = ApiWithOwnStory();

        await EditAsync(api, editor => editor.StoryTitle = "Dock open");

        Assert.Equal(JsonValueKind.Null, SentByline(api).ValueKind);
    }

    [Fact]
    public async Task EditThatMeetsAnEndedStoryLeavesItEnded()
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api, editor => editor.StoryTitle = "Dock open", story => story with { EndsAt = Now });

        Assert.Equal(("Dock open", Now), (api.Stories[0].Title, api.Stories[0].EndsAt));
    }

    [Fact]
    public async Task EditThatMeetsOtherChangesKeepsWhatWasNotTyped()
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api, editor => editor.StoryTitle = "Dock open",
            story => story with { Byline = "Harbour Watch", StartsAt = Now.AddHours(-2), HackingDifficulty = 9 });

        Assert.Equal(("Harbour Watch", Now.AddHours(-2), 9),
            (api.Stories[0].Byline, api.Stories[0].StartsAt, api.Stories[0].HackingDifficulty));
    }

    [Theory]
    [MemberData(nameof(OtherNetworks))]
    public async Task EditThatMeetsAMovedStoryLeavesItWhereItIs(Guid networkId)
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api, editor => editor.StoryTitle = "Dock open",
            story => story with { NetworkId = networkId });

        Assert.Equal(networkId, api.Stories[0].NetworkId);
    }

    [Fact]
    public async Task EditorOffersTheDisabledNetworkTheStoryWasMovedTo()
    {
        NewsEditorViewModel? dialog = null;

        await EditWhileChangedAsync(ApiWithPlantedStory(), editor => dialog = editor,
            story => story with { NetworkId = FakeNewsApi.OldId });

        Assert.Contains(dialog!.Networks, network => network.NetworkId == FakeNewsApi.OldId);
    }

    [Fact]
    public async Task EditThatMeetsACorrectedAuthorKeepsThem()
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api, editor => editor.StoryTitle = "Dock open",
            story => story with { AuthorId = FakeNewsApi.KiraId });

        Assert.Equal(FakeNewsApi.KiraId, api.Stories[0].AuthorId);
    }

    [Fact]
    public async Task ChosenNetworkAndAuthorReplaceTheOnesSavedMeanwhile()
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api,
            editor =>
            {
                editor.Network = editor.Networks.Single(network => network.NetworkId == FakeNewsApi.OuterId);
                editor.Author = new CharacterChoice(FakeNewsApi.KiraId, "#1 Kira");
            },
            story => story with { NetworkId = FakeNewsApi.OldId });

        Assert.Equal((FakeNewsApi.OuterId, FakeNewsApi.KiraId), (api.Stories[0].NetworkId, api.Stories[0].AuthorId));
    }

    [Fact]
    public async Task TypedBylineReplacesTheOneSavedMeanwhile()
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api, editor => editor.Byline = "Night Crew",
            story => story with { Byline = "Harbour Watch" });

        Assert.Equal("Night Crew", api.Stories[0].Byline);
    }

    [Fact]
    public async Task EditKeepsTheTimesOfAStoryEndedWithinItsFirstMinute()
    {
        var api = ApiWithPlantedStory();
        api.Stories[0] = api.Stories[0] with { StartsAt = Now, EndsAt = Now.AddSeconds(40) };

        await EditAsync(api, editor => editor.StoryTitle = "Dock open");

        Assert.Equal((Now, Now.AddSeconds(40)), (api.Stories[0].StartsAt, api.Stories[0].EndsAt));
    }

    [Fact]
    public async Task EditKeepsTheSecondsOfAStoredStart()
    {
        var api = ApiWithPlantedStory();
        api.Stories[0] = api.Stories[0] with { StartsAt = Now.AddHours(-1).AddSeconds(20) };

        await EditAsync(api, editor => editor.StoryTitle = "Dock open");

        Assert.Equal(Now.AddHours(-1).AddSeconds(20), api.Stories[0].StartsAt);
    }

    [Fact]
    public async Task EditThatMeetsAnEndedStoryKeepsTheSecondItEnded()
    {
        var api = ApiWithPlantedStory();

        await EditWhileChangedAsync(api, editor => editor.StoryTitle = "Dock open",
            story => story with { EndsAt = Now.AddSeconds(40) });

        Assert.Equal(Now.AddSeconds(40), api.Stories[0].EndsAt);
    }

    [Fact]
    public async Task DialogSaysWhyTheBylineWasRefused()
    {
        var api = ApiWithPlantedStory();
        api.Failures["edit-news-story"] = new ManagementApiException("errors.invalidByline", HttpStatusCode.BadRequest);

        var editor = await EditAsync(api, editor => editor.Byline = string.Empty);

        Assert.Equal("The byline is required and can be at most 64 characters, without control characters.", editor.ErrorMessage);
    }

    [Fact]
    public async Task EditorPreviewsTheByline()
    {
        var editor = await EditAsync(ApiWithPlantedStory(), _ => { });

        Assert.Equal("Port Authority", editor.ShownAuthor);
    }

    private static JsonElement SentByline(FakeNewsApi api) =>
        JsonElement.Parse(api.Submissions.Single().Body!).GetProperty("byline");

    private static Task<NewsEditorViewModel> EditAsync(FakeNewsApi api, Action<NewsEditorViewModel> edit) =>
        EditAsync(api, editor =>
        {
            edit(editor);
            return editor.SaveCommand.ExecuteAsync();
        });

    private static async Task<NewsEditorViewModel> EditAsync(FakeNewsApi api, Func<NewsEditorViewModel, Task> useEditor)
    {
        var dialogs = new FakeNewsDialogs { OnStoryEditor = useEditor };
        var screen = await OpenPlantedStoryAsync(api, dialogs);
        await screen.EditStoryCommand.ExecuteAsync();
        return dialogs.LastEditor!;
    }

    /// <summary>Edits the story in its dialog and saves twice; another administrator's change is saved first.</summary>
    private static Task<NewsEditorViewModel> EditWhileChangedAsync(FakeNewsApi api, Action<NewsEditorViewModel> edit,
        Func<FakeStory, FakeStory> change) =>
        EditAsync(api, async editor =>
        {
            edit(editor);
            api.Stories[0] = change(api.Stories[0]) with { Version = 2 };
            api.Failures["edit-news-story"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);
            await editor.SaveCommand.ExecuteAsync();
            await editor.SaveCommand.ExecuteAsync();
        });

    private static FakeNewsApi ApiWithOwnStory()
    {
        var api = new FakeNewsApi();
        api.AddStory(Title, FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(3));
        return api;
    }

    private static FakeNewsApi ApiWithPlantedStory(bool canWrite = true)
    {
        var api = new FakeNewsApi { CanWrite = canWrite };
        api.AddStory(Title, FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(3));
        api.Stories[0] = api.Stories[0] with
        {
            AuthorId = FakeNewsApi.OdoId,
            Byline = "Port Authority",
            Planting = new FakePlanting(FakeNewsApi.OdoId, Now.AddHours(-1), 7, 5)
        };
        return api;
    }

    private static async Task<NewsScreenViewModel> OpenPlantedStoryAsync(FakeNewsApi api, FakeNewsDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = await NewsScreens.OpenAsync(api, dialogs, locale);
        await NewsScreens.SelectAsync(screen, Title);
        return screen;
    }
}
