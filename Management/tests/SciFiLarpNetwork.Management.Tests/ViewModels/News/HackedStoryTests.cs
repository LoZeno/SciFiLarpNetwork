using System.Net;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Management.ViewModels.News;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.News;

/// <summary>A story that a hacker changed on a breached network (WEBFORM-14).</summary>
public sealed class HackedStoryTests
{
    private const string HackedTitle = "Fleet lost";
    private static readonly DateTimeOffset Now = FakeNewsApi.Now;

    [Theory]
    [InlineData("en", "Changed by a hacker")]
    [InlineData("it", "Modificata da un hacker")]
    public async Task ListMarksTheStory(string locale, string mark)
    {
        var screen = await NewsScreens.OpenAsync(ApiWithHackedStory(), locale: locale);

        Assert.EndsWith(mark, screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListDoesNotMarkOtherStories()
    {
        var api = new FakeNewsApi();
        api.AddStory("Fleet arrives", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1));

        var screen = await NewsScreens.OpenAsync(api);

        Assert.EndsWith("Active", screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DetailsNameTheHackerAndTheTime()
    {
        var screen = await OpenHackedStoryAsync(ApiWithHackedStory());

        Assert.Equal([$"#2 Odo, {Now.AddMinutes(-5).DateTime:g}"], screen.HackerChanges);
    }

    [Fact]
    public async Task DetailsShowTheTextFromBeforeTheChange()
    {
        var screen = await OpenHackedStoryAsync(ApiWithHackedStory());

        Assert.Equal(("Fleet arrives", "It docks tonight."),
            (screen.EarlierTitle, Assert.IsType<ContentTextBlock>(screen.EarlierPreview.Single()).PlainText));
    }

    [Fact]
    public async Task PicturesOfTheEarlierTextAreShown()
    {
        var api = new FakeNewsApi();
        var picture = api.AddMedia("Harbour", isVideo: false);
        AddHackedStory(api, $"![Harbour at dawn](media:{picture.Id:D})");

        var screen = await OpenHackedStoryAsync(api);
        await NewsScreens.WaitUntilAsync(() => EarlierPicture(screen)?.Content is not null);

        Assert.NotNull(EarlierPicture(screen)?.Content);
    }

    [Fact]
    public async Task DetailsOfOtherStoriesHaveNoMark()
    {
        var api = new FakeNewsApi();
        api.AddStory("Fleet arrives", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1));
        var screen = await NewsScreens.OpenAsync(api);

        await NewsScreens.SelectAsync(screen, "Fleet arrives");

        Assert.False(screen.IsChangedByHacker);
    }

    [Fact]
    public async Task PuttingTheTextBackShowsTheEarlierText()
    {
        var screen = await OpenHackedStoryAsync(ApiWithHackedStory());

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(("Fleet arrives", false), (screen.DetailTitle, screen.IsChangedByHacker));
    }

    [Fact]
    public async Task PuttingTheTextBackTakesTheMarkOffTheList()
    {
        var screen = await OpenHackedStoryAsync(ApiWithHackedStory());

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.EndsWith("Active", screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "The text of “Fleet arrives” is back.")]
    [InlineData("it", "Il testo di “Fleet arrives” è stato ripristinato.")]
    public async Task PuttingTheTextBackIsConfirmed(string locale, string message)
    {
        var screen = await OpenHackedStoryAsync(ApiWithHackedStory(), locale: locale);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task PuttingTheTextBackSendsTheVersionShown()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(new FakeNewsApi.Submission("restore-news-story", """{"version":2}"""), api.Submissions.Single());
    }

    [Fact]
    public async Task NothingIsPutBackWithoutConfirmation()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api, new FakeNewsDialogs { ConfirmResult = false });

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Theory]
    [InlineData("en", "The text of “Fleet arrives” is back. The news could not be loaded again. Choose Show.")]
    [InlineData("it", "Il testo di “Fleet arrives” è stato ripristinato. Non è stato possibile caricare di nuovo le notizie. Scegli Mostra.")]
    public async Task PuttingTheTextBackIsConfirmedWhenTheListCannotBeLoaded(string locale, string message)
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api, locale: locale);
        api.Failures["list-news"] = Timeout();

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task EarlierTextIsShownWhenTheListCannotBeLoaded()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api);
        api.Failures["list-news"] = Timeout();

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(("Fleet arrives", false), (screen.DetailTitle, screen.PutTextBackCommand.CanExecute(null)));
    }

    [Theory]
    [InlineData("en", "The story changed meanwhile. It is now shown as it is.")]
    [InlineData("it", "Nel frattempo la notizia è cambiata. Ora la vedi com'è adesso.")]
    public async Task PuttingBackAStoryChangedMeanwhileSaysSo(string locale, string message)
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api, locale: locale);
        RestoreElsewhere(api);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task StoryChangedMeanwhileIsShownAgain()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api);
        RestoreElsewhere(api);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(("Fleet found", false), (screen.DetailTitle, screen.IsChangedByHacker));
    }

    [Fact]
    public async Task StoryChangedMeanwhileIsListedAgain()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api);
        RestoreElsewhere(api);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.EndsWith("Active", screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoryChangedMeanwhileIsShownWhenTheListCannotBeLoaded()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api);
        RestoreElsewhere(api);
        api.Failures["list-news"] = Timeout();

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(("Fleet found", false), (screen.DetailTitle, screen.IsChangedByHacker));
    }

    [Fact]
    public async Task StoryChangedMeanwhileIsShownWhenTheListDoesNotHaveIt()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api, new FakeNewsDialogs
        {
            OnStoryEditor = editor =>
            {
                editor.SetEnd(Now.AddMinutes(-1));
                return editor.SaveCommand.ExecuteAsync();
            }
        });
        await screen.EditStoryCommand.ExecuteAsync();
        RestoreElsewhere(api);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(("Fleet found", 0), (screen.DetailTitle, screen.Stories.Count));
    }

    [Fact]
    public async Task EndTimeEditThatMeetsAHackersChangeKeepsTheirText()
    {
        var api = ApiWithUnchangedStory();

        await EditWhileHackedAsync(api, editor => editor.SetEnd(Now.AddHours(5)), savesAgain: true);

        Assert.Equal((HackedTitle, "Nobody is left.", Now.AddHours(5)),
            (api.Stories[0].Title, api.Stories[0].Body, api.Stories[0].EndsAt));
    }

    [Theory]
    [InlineData("en", "A hacker changed the title or text at the same time. You now see their text. Your other input is kept: save again.")]
    [InlineData("it", "Un hacker ha modificato il titolo o il testo nello stesso momento. Ora vedi il suo testo. Gli altri dati inseriti sono stati conservati: salva di nuovo.")]
    public async Task EndTimeEditThatMeetsAHackersChangeSaysSo(string locale, string message)
    {
        var editor = await EditWhileHackedAsync(ApiWithUnchangedStory(), edited => edited.SetEnd(Now.AddHours(5)), locale: locale);

        Assert.Equal(message, editor.ErrorMessage);
    }

    [Fact]
    public async Task TypedTextThatMeetsAHackersChangeIsKept()
    {
        var editor = await EditWhileHackedAsync(ApiWithUnchangedStory(), edited => edited.StoryTitle = "Fleet delayed");

        Assert.Equal(("Fleet delayed", "It docks tonight."), (editor.StoryTitle, editor.BodyEditor.Body));
    }

    [Theory]
    [InlineData("en", "A hacker changed the title or text at the same time. Your input is kept: save again to replace their text.")]
    [InlineData("it", "Un hacker ha modificato il titolo o il testo nello stesso momento. I dati inseriti sono stati conservati: salva di nuovo per sostituire il suo testo.")]
    public async Task TypedTextThatMeetsAHackersChangeSaysSo(string locale, string message)
    {
        var editor = await EditWhileHackedAsync(ApiWithUnchangedStory(), edited => edited.StoryTitle = "Fleet delayed",
            locale: locale);

        Assert.Equal(message, editor.ErrorMessage);
    }

    [Fact]
    public async Task ReaderSeesTheMarkButCannotPutTheTextBack()
    {
        var api = new FakeNewsApi { CanWrite = false };
        AddHackedStory(api);

        var screen = await OpenHackedStoryAsync(api);

        Assert.Equal((true, false), (screen.IsChangedByHacker, screen.PutTextBackCommand.CanExecute(null)));
    }

    /// <summary>Edits the story in its dialog and saves; a hacker's change is saved first.</summary>
    private static async Task<NewsEditorViewModel> EditWhileHackedAsync(FakeNewsApi api, Action<NewsEditorViewModel> edit,
        bool savesAgain = false, string locale = "en")
    {
        var dialogs = new FakeNewsDialogs
        {
            OnStoryEditor = async editor =>
            {
                edit(editor);
                api.Stories[0] = Hacked(api.Stories[0], "It docks tonight.");
                api.Failures["edit-news-story"] = Conflict();
                await editor.SaveCommand.ExecuteAsync();
                if (savesAgain)
                {
                    await editor.SaveCommand.ExecuteAsync();
                }
            }
        };
        var screen = await NewsScreens.OpenAsync(api, dialogs, locale);
        await NewsScreens.SelectAsync(screen, "Fleet arrives");
        await screen.EditStoryCommand.ExecuteAsync();
        return dialogs.LastEditor!;
    }

    /// <summary>Another administrator puts a text back, so the next try from this screen is refused.</summary>
    private static void RestoreElsewhere(FakeNewsApi api)
    {
        api.Stories[0] = api.Stories[0] with { Title = "Fleet found", Version = 3, Hack = null };
        api.Failures["restore-news-story"] = Conflict();
    }

    private static ManagementApiException Conflict() => new("errors.concurrentChange", HttpStatusCode.Conflict);

    private static HttpRequestException Timeout() => new("The list did not arrive.");

    private static FakeNewsApi ApiWithUnchangedStory()
    {
        var api = new FakeNewsApi();
        api.AddStory("Fleet arrives", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1), "It docks tonight.");
        return api;
    }

    private static FakeNewsApi ApiWithHackedStory()
    {
        var api = new FakeNewsApi();
        AddHackedStory(api);
        return api;
    }

    private static void AddHackedStory(FakeNewsApi api, string earlierBody = "It docks tonight.")
    {
        api.AddStory("Fleet arrives", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1));
        api.Stories[0] = Hacked(api.Stories[0], earlierBody);
    }

    private static FakeStory Hacked(FakeStory story, string earlierBody) => story with
    {
        Title = HackedTitle,
        Body = "Nobody is left.",
        Version = 2,
        Hack = new FakeHack("Fleet arrives", earlierBody, FakeNewsApi.OdoId, Now.AddMinutes(-5))
    };

    private static async Task<NewsScreenViewModel> OpenHackedStoryAsync(FakeNewsApi api, FakeNewsDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = await NewsScreens.OpenAsync(api, dialogs, locale);
        await NewsScreens.SelectAsync(screen, HackedTitle);
        return screen;
    }

    private static ContentPreviewPicture? EarlierPicture(NewsScreenViewModel screen) =>
        screen.EarlierPreview.OfType<ContentPreviewPicture>().SingleOrDefault();
}
