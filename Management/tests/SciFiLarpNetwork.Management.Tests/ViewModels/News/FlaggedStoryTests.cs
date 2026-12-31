using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.ViewModels.News;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.News;

/// <summary>A planted story that a character flagged as fake (SPEC-71).</summary>
public sealed class FlaggedStoryTests
{
    private const string Title = "Dock closed";
    private static readonly DateTimeOffset Now = FakeNewsApi.Now;

    [Theory]
    [InlineData("en", " · Planted · Flagged as fake")]
    [InlineData("it", " · Falsa · Segnalata come falsa")]
    public async Task ListMarksTheStory(string locale, string marks)
    {
        var screen = await NewsScreens.OpenAsync(ApiWithFlaggedStory(), locale: locale);

        Assert.EndsWith(marks, screen.Stories.Single().DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DetailsMarkTheStory()
    {
        var screen = await OpenStoryAsync(ApiWithFlaggedStory());

        Assert.Equal("Planted · Flagged as fake", screen.HackMarks);
    }

    [Fact]
    public async Task DetailsSayWhoFlaggedItAndWhen()
    {
        var screen = await OpenStoryAsync(ApiWithFlaggedStory());

        Assert.Equal($"Flagged as fake by #1 Kira on {Now.DateTime:g}", screen.DetailFlaggedBy);
    }

    [Fact]
    public async Task OtherPlantedStoriesHaveNoFlagToRemove()
    {
        var api = ApiWithFlaggedStory();
        api.Stories[0] = api.Stories[0] with { Flag = null };

        var screen = await OpenStoryAsync(api);

        Assert.Equal((false, false), (screen.IsFlaggedAsFake, screen.OffersRemoveFlag));
    }

    [Theory]
    [InlineData("en", "“Dock closed” is no longer flagged as fake.")]
    [InlineData("it", "“Dock closed” non è più segnalata come falsa.")]
    public async Task RemovingTheFlagIsConfirmed(string locale, string message)
    {
        var screen = await OpenStoryAsync(ApiWithFlaggedStory(), locale: locale);

        await screen.RemoveFlagCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task RemovingTheFlagSendsTheVersionShown()
    {
        var api = ApiWithFlaggedStory();
        var screen = await OpenStoryAsync(api);

        await screen.RemoveFlagCommand.ExecuteAsync();

        Assert.Equal(new FakeNewsApi.Submission("remove-fake-flag", """{"version":1}"""), api.Submissions.Single());
    }

    [Fact]
    public async Task RemovedFlagIsNoLongerShown()
    {
        var screen = await OpenStoryAsync(ApiWithFlaggedStory());

        await screen.RemoveFlagCommand.ExecuteAsync();

        Assert.Equal(("Planted", false), (screen.HackMarks, screen.RemoveFlagCommand.CanExecute(null)));
    }

    [Fact]
    public async Task FlagStaysWithoutConfirmation()
    {
        var api = ApiWithFlaggedStory();
        var screen = await OpenStoryAsync(api, new FakeNewsDialogs { ConfirmResult = false });

        await screen.RemoveFlagCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task StoryChangedMeanwhileIsShownAgainWithItsFlag()
    {
        var api = ApiWithFlaggedStory();
        var screen = await OpenStoryAsync(api);
        api.Stories[0] = api.Stories[0] with { Title = "Dock open", Version = 2 };
        api.Failures["remove-fake-flag"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);

        await screen.RemoveFlagCommand.ExecuteAsync();

        Assert.Equal(("Dock open", true), (screen.DetailTitle, screen.IsFlaggedAsFake));
    }

    [Fact]
    public async Task ReaderSeesTheFlagButCannotRemoveIt()
    {
        var screen = await OpenStoryAsync(ApiWithFlaggedStory(canWrite: false));

        Assert.Equal((true, false), (screen.IsFlaggedAsFake, screen.OffersRemoveFlag));
    }

    private static FakeNewsApi ApiWithFlaggedStory(bool canWrite = true)
    {
        var api = new FakeNewsApi { CanWrite = canWrite };
        api.AddStory(Title, FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(3));
        api.Stories[0] = api.Stories[0] with
        {
            AuthorId = FakeNewsApi.OdoId,
            Byline = "Port Authority",
            Planting = new FakePlanting(FakeNewsApi.OdoId, Now.AddHours(-1), 7, 5),
            Flag = new FakeFlag(FakeNewsApi.KiraId, Now)
        };
        return api;
    }

    private static async Task<NewsScreenViewModel> OpenStoryAsync(FakeNewsApi api, FakeNewsDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = await NewsScreens.OpenAsync(api, dialogs, locale);
        await NewsScreens.SelectAsync(screen, Title);
        return screen;
    }
}
