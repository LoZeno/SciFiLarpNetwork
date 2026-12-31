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

    [Fact]
    public async Task StoryChangedMeanwhileIsShownAgain()
    {
        var api = ApiWithHackedStory();
        var screen = await OpenHackedStoryAsync(api);
        api.Stories[0] = api.Stories[0] with { Title = "Fleet found", Version = 3 };
        api.Failures["restore-news-story"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);

        await screen.PutTextBackCommand.ExecuteAsync();

        Assert.Equal(("Fleet found", true), (screen.DetailTitle, screen.HasStatusMessage));
    }

    [Fact]
    public async Task ReaderSeesTheMarkButCannotPutTheTextBack()
    {
        var api = new FakeNewsApi { CanWrite = false };
        AddHackedStory(api);

        var screen = await OpenHackedStoryAsync(api);

        Assert.Equal((true, false), (screen.IsChangedByHacker, screen.PutTextBackCommand.CanExecute(null)));
    }

    private static FakeNewsApi ApiWithHackedStory()
    {
        var api = new FakeNewsApi();
        AddHackedStory(api);
        return api;
    }

    private static void AddHackedStory(FakeNewsApi api, string earlierBody = "It docks tonight.")
    {
        api.AddStory(HackedTitle, FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1), "Nobody is left.");
        api.Stories[0] = api.Stories[0] with
        {
            Version = 2,
            Hack = new FakeHack("Fleet arrives", earlierBody, FakeNewsApi.OdoId, Now.AddMinutes(-5))
        };
    }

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
