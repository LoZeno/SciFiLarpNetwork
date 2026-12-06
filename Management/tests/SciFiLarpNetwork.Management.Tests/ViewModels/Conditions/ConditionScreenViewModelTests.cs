using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Conditions;

public sealed class ConditionScreenViewModelTests
{
    [Fact]
    public async Task CharactersAreListedAndNoneIsSelected()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        api.AddCharacter("Odo", isArchived: true);

        var screen = await LoadedScreenAsync(api);

        Assert.Equal(("#1 Kira — Ann", "Select a character to see their conditions."),
            (string.Join(", ", screen.Characters.Select(character => character.DisplayName)), screen.ConditionsPlaceholder));
    }

    [Fact]
    public async Task ShowingArchivedCharactersTagsThem()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Odo", isArchived: true);
        var screen = await LoadedScreenAsync(api);

        screen.ShowArchivedCharacters = true;
        await WaitForAsync(() => screen.Characters.Count == 1);

        Assert.Equal("#1 Odo — Ann (Archived)", screen.Characters.Single().DisplayName);
    }

    [Fact]
    public async Task SearchShowsOnlyMatchingCharacters()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        api.AddCharacter("Odo");
        var screen = await LoadedScreenAsync(api);

        screen.CharacterSearch = "od";
        await screen.SearchCommand.ExecuteAsync();

        Assert.Equal(["#2 Odo — Ann"], screen.Characters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task NextPageShowsTheFollowingCharacters()
    {
        var api = new FakeConditionApi { PageSize = 1 };
        api.AddCharacter("Kira");
        api.AddCharacter("Odo");
        var screen = await LoadedScreenAsync(api);

        await screen.NextCommand.ExecuteAsync();

        Assert.Equal(["#2 Odo — Ann"], screen.Characters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task SelectedCharacterShowsItsConditionsByNameWithTheirDescriptions()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        FakeConditionApi.Assign(kira, api.AddCondition("Rash", "Itches", isArchived: true));
        FakeConditionApi.Assign(kira, api.AddCondition("Fever", "Feels weak"));
        var screen = await LoadedScreenAsync(api);

        await SelectAsync(screen, 0);
        screen.SelectedCondition = screen.Conditions[0];

        Assert.Equal(("Fever, Rash (Archived)", "Feels weak"),
            (string.Join(", ", screen.Conditions.Select(condition => condition.DisplayName)), screen.SelectedDescription));
    }

    [Fact]
    public async Task CharacterWithoutConditionsSaysSo()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        var screen = await LoadedScreenAsync(api);

        await SelectAsync(screen, 0);

        Assert.Equal("This character has no conditions.", screen.ConditionsPlaceholder);
    }

    [Fact]
    public async Task AssignOffersOnlyActiveConditionsTheCharacterDoesNotHave()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        FakeConditionApi.Assign(kira, api.AddCondition("Fever"));
        api.AddCondition("Rash", isArchived: true);
        api.AddCondition("Blight");
        var dialogs = new FakeConditionDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);

        await screen.AssignCommand.ExecuteAsync();

        Assert.Equal(("Assign a condition to Kira", "Blight"),
            (dialogs.LastAssign!.Title, string.Join(", ", dialogs.LastAssign.Conditions.Select(condition => condition.Name))));
    }

    [Fact]
    public async Task AssigningAConditionAsksFirstThenSendsTheShownVersion()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        var fever = api.AddCondition("Fever");
        var dialogs = new FakeConditionDialogs { OnAssign = ChooseFirstAsync };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);

        await screen.AssignCommand.ExecuteAsync();

        Assert.Equal(
            ("Assign the condition “Fever” to Kira?", $$"""{"version":1,"conditionId":"{{fever.Id:D}}"}""", "Fever", true,
                "Action completed."),
            (dialogs.Confirmations.Single().Message, api.Submissions.Single().Body,
                string.Join(", ", screen.Conditions.Select(condition => condition.Name)), dialogs.LastAssign!.IsAssigned,
                screen.StatusMessage));
    }

    [Fact]
    public async Task DecliningTheAssignConfirmationSendsNothingAndKeepsTheDialogOpen()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        api.AddCondition("Fever");
        var dialogs = new FakeConditionDialogs { ConfirmResult = false, OnAssign = ChooseFirstAsync };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);

        await screen.AssignCommand.ExecuteAsync();

        Assert.Equal((0, false), (api.Submissions.Count, dialogs.LastAssign!.IsAssigned));
    }

    [Fact]
    public async Task FailedAssignmentShowsTheErrorInTheDialogAndReloadsTheConditions()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        var fever = api.AddCondition("Fever");
        api.BeforeSubmit = _ =>
        {
            FakeConditionApi.Assign(kira, fever);
            kira.Version++;
        };
        var dialogs = new FakeConditionDialogs { OnAssign = ChooseFirstAsync };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);

        await screen.AssignCommand.ExecuteAsync();

        Assert.Equal(("Someone else changed this item. Reload it and try again.", false, "Fever"),
            (dialogs.LastAssign!.ErrorMessage, dialogs.LastAssign.IsAssigned,
                string.Join(", ", screen.Conditions.Select(condition => condition.Name))));
    }

    [Fact]
    public async Task RemovingAConditionAsksFirstAndSendsTheShownVersion()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        var fever = api.AddCondition("Fever");
        FakeConditionApi.Assign(kira, fever);
        var dialogs = new FakeConditionDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);
        screen.SelectedCondition = screen.Conditions[0];

        await screen.RemoveCommand.ExecuteAsync();

        Assert.Equal(
            ("Remove the condition “Fever” from Kira? The condition stays in the catalog.",
                $$"""{"version":1,"conditionId":"{{fever.Id:D}}"}""", 0, "This character has no conditions."),
            (dialogs.Confirmations.Single().Message, api.Submissions.Single().Body, screen.Conditions.Count,
                screen.ConditionsPlaceholder));
    }

    [Fact]
    public async Task DecliningTheRemoveConfirmationSendsNothing()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        FakeConditionApi.Assign(kira, api.AddCondition("Fever"));
        var dialogs = new FakeConditionDialogs { ConfirmResult = false };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);
        screen.SelectedCondition = screen.Conditions[0];

        await screen.RemoveCommand.ExecuteAsync();

        Assert.Equal((0, 1), (api.Submissions.Count, screen.Conditions.Count));
    }

    [Fact]
    public async Task FailedRemovalReportsTheErrorAndShowsTheLatestConditions()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        FakeConditionApi.Assign(kira, api.AddCondition("Fever"));
        api.SubmitFailures["remove-condition"] =
            new ManagementApiException("errors.conditionNotAssigned", HttpStatusCode.Conflict);
        var screen = await LoadedScreenAsync(api);
        await SelectAsync(screen, 0);
        screen.SelectedCondition = screen.Conditions[0];
        kira.Conditions.Clear();

        await screen.RemoveCommand.ExecuteAsync();

        Assert.Equal(("The character does not have this condition.", 0), (screen.StatusMessage, screen.Conditions.Count));
    }

    [Fact]
    public async Task ReaderSeesConditionsButCannotChangeThem()
    {
        var api = new FakeConditionApi { CanWrite = false };
        var kira = api.AddCharacter("Kira");
        FakeConditionApi.Assign(kira, api.AddCondition("Fever"));
        var screen = await LoadedScreenAsync(api);
        await SelectAsync(screen, 0);
        screen.SelectedCondition = screen.Conditions[0];

        Assert.Equal((false, false, false, true),
            (screen.CanWrite, screen.AssignCommand.CanExecute(null), screen.RemoveCommand.CanExecute(null),
                screen.CatalogCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ChangesInTheCatalogRefreshTheShownConditions()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        var fever = api.AddCondition("Fever");
        FakeConditionApi.Assign(kira, fever);
        var dialogs = new FakeConditionDialogs
        {
            OnCatalog = async catalog =>
            {
                catalog.SelectedEntry = catalog.Entries[0];
                await catalog.ToggleArchivedCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        await SelectAsync(screen, 0);

        await screen.CatalogCommand.ExecuteAsync();

        Assert.Equal("Fever (Archived)", screen.Conditions.Single().DisplayName);
    }

    [Fact]
    public async Task ItalianLabelsUseTheFeminineCondizione()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter("Kira");
        FakeConditionApi.Assign(kira, api.AddCondition("Febbre", isArchived: true));
        var screen = await LoadedScreenAsync(api, locale: "it");

        await SelectAsync(screen, 0);

        Assert.Equal(("Condizioni", "Catalogo delle condizioni…", "Febbre (Archiviata)"),
            (screen.ConditionsHeading, screen.CatalogLabel, screen.Conditions.Single().DisplayName));
    }

    [Theory]
    [InlineData("en", "Show all characters")]
    [InlineData("it", "Mostra tutti i personaggi")]
    public async Task ClearSearchLabelShowsAllCharacters(string locale, string expected)
    {
        var screen = await LoadedScreenAsync(new FakeConditionApi(), locale: locale);

        Assert.Equal(expected, screen.ClearSearchLabel);
    }

    internal static async Task<ConditionScreenViewModel> LoadedScreenAsync(
        FakeConditionApi api, FakeConditionDialogs? dialogs = null, string locale = "en")
    {
        var screen = new ConditionScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeConditionDialogs(),
            "http://localhost:5000/api", locale, FakeConditionApi.ConditionsHref);
        await screen.LoadAsync();
        return screen;
    }

    internal static async Task SelectAsync(ConditionScreenViewModel screen, int index)
    {
        screen.SelectedCharacter = screen.Characters[index];
        await WaitForAsync(() => !screen.IsBusy);
    }

    private static async Task ChooseFirstAsync(ConditionAssignViewModel dialog)
    {
        dialog.SelectedCondition = dialog.Conditions[0];
        await dialog.AssignCommand.ExecuteAsync();
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }
}
