using System.Net;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Common.Localization;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.GameSettings;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;

public sealed class GameSettingsScreenViewModelTests
{
    private const int WaitTimes = 0;
    private const int FailureUsesUpInputs = 1;
    private const int OpenToEveryone = 2;

    [Theory]
    [InlineData("en", new[] { "Wait times", "Failure uses up the inputs", "Open to everyone", "Hacking" })]
    [InlineData("it", new[] { "Tempi di attesa", "Il fallimento consuma i componenti", "Aperto a tutti", "Hacking" })]
    public async Task ScreenShowsEverySection(string locale, string[] titles)
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi(), locale: locale);

        Assert.Equal(titles, screen.Sections.Select(section => section.Title));
    }

    [Theory]
    [InlineData("en", "Medical analysis (seconds)", "Default: 30")]
    [InlineData("it", "Analisi medica (secondi)", "Predefinito: 30")]
    public async Task WaitTimeShowsItsLabelAndDefault(string locale, string label, string defaultText)
    {
        var wait = MedicalAnalysisWait(await LoadedAsync(new FakeGameSettingsApi(), locale: locale));

        Assert.Equal((label, defaultText), (wait.Label, wait.DefaultText));
    }

    [Theory]
    [InlineData("en", "Item identification (seconds)", "Default: 5")]
    [InlineData("en", "Substance identification (seconds)", "Default: 5")]
    [InlineData("it", "Identificazione oggetti (secondi)", "Predefinito: 5")]
    [InlineData("it", "Identificazione sostanze (secondi)", "Predefinito: 5")]
    public async Task IdentificationWaitShowsItsDefault(string locale, string label, string defaultText)
    {
        var wait = Wait(await LoadedAsync(new FakeGameSettingsApi(), locale: locale), label);

        Assert.Equal((defaultText, "5"), (wait.DefaultText, wait.Text));
    }

    [Theory]
    [InlineData("Item identification (seconds)", "itemIdentificationSeconds")]
    [InlineData("Substance identification (seconds)", "substanceIdentificationSeconds")]
    public async Task SaveStoresTheEditedIdentificationWait(string label, string setting)
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        Wait(screen, label).Text = "0";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(0, api.WaitTimes.Values[setting]!.GetValue<int>());
    }

    [Theory]
    [InlineData("Item identification (seconds)")]
    [InlineData("Substance identification (seconds)")]
    public async Task IdentificationWaitOutsideTheLimitsCannotBeSaved(string label)
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());

        Wait(screen, label).Text = "601";

        Assert.False(screen.Sections[WaitTimes].SaveCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("en", "Substance identification", "Default: Off")]
    [InlineData("it", "Identificazione delle sostanze", "Predefinito: Disattivo")]
    public async Task SwitchShowsItsLabelAndDefault(string locale, string label, string defaultText)
    {
        var row = FirstSwitch(await LoadedAsync(new FakeGameSettingsApi(), locale: locale), OpenToEveryone);

        Assert.Equal((label, defaultText), (row.Label, row.DefaultText));
    }

    [Theory]
    [InlineData("en", "Game settings", "Save", "Discard changes", "Restore defaults")]
    [InlineData("it", "Impostazioni di gioco", "Salva", "Annulla le modifiche", "Ripristina i predefiniti")]
    public async Task HeadingAndCommandsAreLocalized(string locale, string heading, string save, string discard, string restore)
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi(), locale: locale);

        Assert.Equal((heading, save, discard, restore),
            (screen.Heading, screen.SaveLabel, screen.DiscardLabel, screen.RestoreDefaultsLabel));
    }

    [Fact]
    public async Task SaveStoresTheEditedWaitTime()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        MedicalAnalysisWait(screen).Text = "600";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(600, api.WaitTimes.Values["medicalAnalysisSeconds"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(FailureUsesUpInputs, "medicalChemistryLab")]
    [InlineData(OpenToEveryone, "substanceIdentification")]
    public async Task SaveStoresTheEditedSwitch(int section, string setting)
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        FirstSwitch(screen, section).IsOn = true;

        await screen.Sections[section].SaveCommand.ExecuteAsync();

        Assert.True((section == OpenToEveryone ? api.OpenToEveryone : api.FailureUsesUpInputs).Values[setting]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("en", "“Wait times” saved.")]
    [InlineData("it", "«Tempi di attesa»: impostazioni salvate.")]
    public async Task SaveIsReported(string locale, string message)
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi(), locale: locale);
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Theory]
    [InlineData("en", "Save the changes to “Wait times”? They apply to the running game.")]
    [InlineData("it", "Salvare le modifiche a «Tempi di attesa»? Valgono per il gioco in corso.")]
    public async Task SaveAsksForConfirmation(string locale, string question)
    {
        var dialogs = new FakeGameSettingsDialogs();
        var screen = await LoadedAsync(new FakeGameSettingsApi(), dialogs, locale);
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(question, dialogs.LastConfirmation?.Message);
    }

    [Fact]
    public async Task CancelledSaveStoresNothing()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api, new FakeGameSettingsDialogs { ConfirmResult = false });
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(0, api.WaitTimes.Version);
    }

    [Fact]
    public async Task CancelledSaveKeepsTheEdit()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi(), new FakeGameSettingsDialogs { ConfirmResult = false });
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal("10", MedicalAnalysisWait(screen).Text);
    }

    [Fact]
    public async Task SavingOneSectionKeepsTheEditsOfAnother()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());
        FirstSwitch(screen, OpenToEveryone).IsOn = true;
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.True(FirstSwitch(screen, OpenToEveryone).IsOn);
    }

    [Fact]
    public async Task SaveIsNotOfferedWithoutAChange()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());

        Assert.False(screen.Sections[WaitTimes].SaveCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("en", "601", "Use a whole number from 0 to 600 seconds.")]
    [InlineData("en", "-1", "Use a whole number from 0 to 600 seconds.")]
    [InlineData("en", "1.5", "Use a whole number from 0 to 600 seconds.")]
    [InlineData("en", "", "Use a whole number from 0 to 600 seconds.")]
    [InlineData("it", "601", "Usa un numero intero da 0 a 600 secondi.")]
    [InlineData("it", "-1", "Usa un numero intero da 0 a 600 secondi.")]
    public async Task WaitOutsideTheLimitsIsExplained(string locale, string text, string message)
    {
        var wait = MedicalAnalysisWait(await LoadedAsync(new FakeGameSettingsApi(), locale: locale));

        wait.Text = text;

        Assert.Equal(message, wait.Error);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("600")]
    public async Task WaitAtTheLimitsIsAccepted(string text)
    {
        var wait = MedicalAnalysisWait(await LoadedAsync(new FakeGameSettingsApi()));

        wait.Text = text;

        Assert.Null(wait.Error);
    }

    [Fact]
    public async Task WaitOutsideTheLimitsCannotBeSaved()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());

        MedicalAnalysisWait(screen).Text = "601";

        Assert.False(screen.Sections[WaitTimes].SaveCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("en", "Use a whole number from 0 to 600 seconds.")]
    [InlineData("it", "Usa un numero intero da 0 a 600 secondi.")]
    public async Task WaitRefusedByTheServerIsExplained(string locale, string message)
    {
        var api = new FakeGameSettingsApi
        {
            NextSaveFailure = new ManagementApiException("errors.invalidWaitTime", HttpStatusCode.BadRequest)
        };
        var screen = await LoadedAsync(api, locale: locale);
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task DiscardShowsTheSavedValuesAgain()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());
        MedicalAnalysisWait(screen).Text = "601";

        await screen.Sections[WaitTimes].DiscardCommand.ExecuteAsync();

        Assert.Equal("30", MedicalAnalysisWait(screen).Text);
    }

    [Fact]
    public async Task DiscardTurnsAnEditedSwitchBack()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());
        FirstSwitch(screen, FailureUsesUpInputs).IsOn = true;

        await screen.Sections[FailureUsesUpInputs].DiscardCommand.ExecuteAsync();

        Assert.False(FirstSwitch(screen, FailureUsesUpInputs).IsOn);
    }

    [Fact]
    public async Task RestoreDefaultsSavesTheDefaults()
    {
        var api = new FakeGameSettingsApi();
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 5);
        var screen = await LoadedAsync(api);

        await screen.Sections[WaitTimes].RestoreDefaultsCommand.ExecuteAsync();

        Assert.True(JsonNode.DeepEquals(api.WaitTimes.Defaults, api.WaitTimes.Values));
    }

    [Fact]
    public async Task RestoreDefaultsAsksForConfirmation()
    {
        var api = new FakeGameSettingsApi();
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 5);
        var dialogs = new FakeGameSettingsDialogs { ConfirmResult = false };
        var screen = await LoadedAsync(api, dialogs);

        await screen.Sections[WaitTimes].RestoreDefaultsCommand.ExecuteAsync();

        Assert.Equal(
            ("Restore the defaults of “Wait times”? They are saved and apply to the running game.", 1),
            (dialogs.LastConfirmation?.Message, api.WaitTimes.Version));
    }

    [Fact]
    public async Task RestoreDefaultsIsNotOfferedWhileTheDefaultsAreInForce()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());

        Assert.False(screen.Sections[WaitTimes].RestoreDefaultsCommand.CanExecute(null));
    }

    [Fact]
    public async Task SaveAfterAnotherAdministratorsChangeOverwritesNothing()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        await SaveOverAnotherChangeAsync(api, screen);

        Assert.Equal((99, 30),
            (api.WaitTimes.Values["biochemistryLabSeconds"]!.GetValue<int>(),
                api.WaitTimes.Values["medicalAnalysisSeconds"]!.GetValue<int>()));
    }

    [Fact]
    public async Task RefusedSaveShowsTheOtherAdministratorsChange()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);

        await SaveOverAnotherChangeAsync(api, screen);

        Assert.Equal(["30", "45", "99", "45", "5", "5"],
            screen.Sections[WaitTimes].Rows.Cast<NumberRowViewModel>().Select(row => row.Text));
    }

    [Theory]
    [InlineData("en", "Someone else changed “Wait times”, so your change was not saved. The saved values are shown now; make your change again if it is still needed.")]
    [InlineData("it", "Qualcun altro ha modificato «Tempi di attesa», quindi la tua modifica non è stata salvata. Ora sono mostrati i valori salvati; ripeti la modifica se serve ancora.")]
    public async Task RefusedSaveIsExplained(string locale, string message)
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api, locale: locale);

        await SaveOverAnotherChangeAsync(api, screen);

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task RefusedSaveKeepsTheEditsOfAnotherSection()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        FirstSwitch(screen, OpenToEveryone).IsOn = true;

        await SaveOverAnotherChangeAsync(api, screen);

        Assert.True(FirstSwitch(screen, OpenToEveryone).IsOn);
    }

    [Fact]
    public async Task SaveWorksAgainAfterARefusedSave()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        await SaveOverAnotherChangeAsync(api, screen);
        MedicalAnalysisWait(screen).Text = "10";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(10, api.WaitTimes.Values["medicalAnalysisSeconds"]!.GetValue<int>());
    }

    [Fact]
    public async Task ReaderCannotEdit()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi { CanWrite = false });

        Assert.Equal((false, false), (screen.CanWrite, screen.Sections.Any(section => section.CanEdit)));
    }

    [Fact]
    public async Task ReaderSeesTheValues()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi { CanWrite = false });

        Assert.Equal("30", MedicalAnalysisWait(screen).Text);
    }

    [Fact]
    public async Task LanguageChangeKeepsAnEdit()
    {
        var screen = await LoadedAsync(new FakeGameSettingsApi());
        MedicalAnalysisWait(screen).Text = "10";

        screen.Locale = "it";

        Assert.Equal(("10", "Analisi medica (secondi)", "Tempi di attesa"),
            (MedicalAnalysisWait(screen).Text, MedicalAnalysisWait(screen).Label, screen.Sections[WaitTimes].Title));
    }

    [Fact]
    public async Task EditKeptOverALanguageChangeStillNoticesAnotherChange()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedAsync(api);
        MedicalAnalysisWait(screen).Text = "10";
        api.WaitTimes.ChangeElsewhere("biochemistryLabSeconds", 99);
        screen.Locale = "it";

        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();

        Assert.Equal(99, api.WaitTimes.Values["biochemistryLabSeconds"]!.GetValue<int>());
    }

    private static async Task SaveOverAnotherChangeAsync(FakeGameSettingsApi api, GameSettingsScreenViewModel screen)
    {
        api.WaitTimes.ChangeElsewhere("biochemistryLabSeconds", 99);
        MedicalAnalysisWait(screen).Text = "10";
        await screen.Sections[WaitTimes].SaveCommand.ExecuteAsync();
    }

    private static NumberRowViewModel MedicalAnalysisWait(GameSettingsScreenViewModel screen) =>
        (NumberRowViewModel)screen.Sections[WaitTimes].Rows[0];

    private static NumberRowViewModel Wait(GameSettingsScreenViewModel screen, string label) =>
        screen.Sections[WaitTimes].Rows.Cast<NumberRowViewModel>().Single(row => row.Label == label);

    private static SwitchRowViewModel FirstSwitch(GameSettingsScreenViewModel screen, int section) =>
        (SwitchRowViewModel)screen.Sections[section].Rows[0];

    private static async Task<GameSettingsScreenViewModel> LoadedAsync(
        FakeGameSettingsApi api,
        FakeGameSettingsDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = new GameSettingsScreenViewModel(api, new JsonLocalizer(new LocalizationCatalog()),
            dialogs ?? new FakeGameSettingsDialogs(), "http://localhost:5000/api", locale, FakeGameSettingsApi.SettingsHref);
        await screen.LoadAsync();
        return screen;
    }
}
