using System.Net;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Common.Localization;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.GameSettings;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;

/// <summary>What the Hacking section (SPEC-26) adds to the rules every section follows.</summary>
public sealed class HackingSettingsSectionTests
{
    private const string KeystrokeCap = "maxKeystrokesPerSecond";
    private const string HitsBase = "requiredHitsBase";

    [Theory]
    [InlineData("en", new[]
    {
        "Penalty characters: 0", "Keystroke cap (keys per second): 3", "Hits base: 4", "Hits per difficulty level: 1",
        "Duration base (seconds): 44", "Duration per hacking level (seconds): 12",
        "Cooldown per difficulty level (seconds, 0 turns it off): 120", "Encryption per level (seconds): 30",
        "Cost of a group (%): 50", "Limit the encryption time: On", "Longest encryption time (minutes): 15",
        "Smallest count of a whole: 10", "Alert interval (minutes): 3", "Alert chance per level (%, 0 turns alerts off): 10",
        "Minimum planting level: 3", "Planting bonus: 2", "Life of a planted story (hours): 4", "Remote difficulty bonus: 2",
        "Show levels to hackers: Off"
    })]
    [InlineData("it", new[]
    {
        "Caratteri penalità: 0", "Limite di digitazione (tasti al secondo): 3", "Colpi di base: 4",
        "Colpi per livello di difficoltà: 1", "Durata di base (secondi): 44", "Durata per livello di hacking (secondi): 12",
        "Attesa dopo un fallimento per livello di difficoltà (secondi, 0 la disattiva): 120",
        "Cifratura per livello (secondi): 30", "Costo di un gruppo (%): 50", "Limita il tempo di cifratura: Attivo",
        "Tempo massimo di cifratura (minuti): 15", "Conteggio minimo di un insieme: 10",
        "Intervallo degli avvisi (minuti): 3", "Probabilità di avviso per livello (%, 0 disattiva gli avvisi): 10",
        "Livello minimo per notizie false: 3", "Bonus di difficoltà per notizie false: 2",
        "Durata di una notizia falsa (ore): 4", "Bonus di difficoltà remota: 2",
        "Mostra i livelli agli hacker: Disattivo"
    })]
    public async Task SectionShowsEverySettingWithItsDefault(string locale, string[] settings)
    {
        var section = await LoadedAsync(new FakeGameSettingsApi(), locale: locale);

        Assert.Equal(settings, section.Rows.Select(row => $"{row.Label}: {row.DefaultText.Split(": ")[1]}"));
    }

    [Theory]
    [InlineData("en", "encryptionGroupPercent",
        "A folder, inbox, Storage or datapad takes this part of the time its files or messages would take one by one.")]
    [InlineData("en", "limitsEncryptionTime",
        "A folder, inbox, Storage or datapad never takes longer than the longest time below.")]
    [InlineData("it", "longestEncryptionMinutes",
        "Usato solo se il tempo di cifratura è limitato. Un singolo file o messaggio può richiedere di più.")]
    [InlineData("it", "encryptionMinimumItems",
        "Una casella, un Archivio o un datapad intero conta almeno come questo numero di file, anche se è vuoto.")]
    [InlineData("en", "alertIntervalMinutes",
        "Each time a hacker has spent this long in a network on a game day, every defender may notice. A change applies to breaches started afterwards.")]
    [InlineData("it", "alertChancePerLevel",
        "La probabilità che un difensore se ne accorga, moltiplicata per il suo livello di sicurezza informatica. Una modifica vale per le violazioni iniziate dopo.")]
    [InlineData("en", KeystrokeCap, null)]
    public async Task SettingThatNeedsItIsExplained(string locale, string setting, string? hint)
    {
        var section = await LoadedAsync(new FakeGameSettingsApi(), locale: locale);

        Assert.Equal(hint, section.Rows.Single(row => row.Name == setting).Hint);
    }

    [Theory]
    [InlineData("en", "encryptionGroupPercent", "100", "Use a whole number from 1 to 99.")]
    [InlineData("en", "alertIntervalMinutes", "0", "Use a whole number from 1 to 60.")]
    [InlineData("it", "alertChancePerLevel", "101", "Usa un numero intero da 0 a 100.")]
    [InlineData("en", "minimumPlantingLevel", "0", "Use a whole number from 1 to 20.")]
    [InlineData("it", "plantingBonus", "11", "Usa un numero intero da 0 a 10.")]
    [InlineData("en", "plantedStoryHours", "73", "Use a whole number from 1 to 72.")]
    [InlineData("it", "remoteDifficultyBonus", "11", "Usa un numero intero da 0 a 10.")]
    [InlineData("en", "longestEncryptionMinutes", "241", "Use a whole number from 1 to 240.")]
    [InlineData("en", "encryptionMinimumItems", "0", "Use a whole number from 1 to 200.")]
    [InlineData("en", KeystrokeCap, "0", "Use a whole number from 1 to 20.")]
    [InlineData("en", KeystrokeCap, "21", "Use a whole number from 1 to 20.")]
    [InlineData("en", "penaltyCharacterCount", "32", "Use a whole number from 0 to 31.")]
    [InlineData("it", KeystrokeCap, "0", "Usa un numero intero da 1 a 20.")]
    public async Task NumberOutsideItsLimitsIsExplained(string locale, string setting, string text, string message)
    {
        var row = Number(await LoadedAsync(new FakeGameSettingsApi(), locale: locale), setting);

        row.Text = text;

        Assert.Equal(message, row.Error);
    }

    [Fact]
    public async Task NumberOutsideItsLimitsCannotBeSaved()
    {
        var section = await LoadedAsync(new FakeGameSettingsApi());

        Number(section, KeystrokeCap).Text = "21";

        Assert.False(section.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task SaveStoresEveryValueOfTheSection()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        Number(section, KeystrokeCap).Text = "5";
        ShowLevels(section).IsOn = true;

        await section.SaveCommand.ExecuteAsync();

        var expected = api.Hacking.Defaults.DeepClone().AsObject();
        expected[KeystrokeCap] = 5;
        expected["showLevelsToHackers"] = true;
        Assert.True(JsonNode.DeepEquals(expected, api.Hacking.Values), api.Hacking.Values.ToJsonString());
    }

    [Fact]
    public async Task RestoreDefaultsSavesTheDefaults()
    {
        var api = new FakeGameSettingsApi();
        api.Hacking.ChangeElsewhere(KeystrokeCap, 9);
        var section = await LoadedAsync(api);

        await section.RestoreDefaultsCommand.ExecuteAsync();

        Assert.True(JsonNode.DeepEquals(api.Hacking.Defaults, api.Hacking.Values));
    }

    [Theory]
    [InlineData("en", "errors.noRequiredHits", "Hits base and hits per difficulty level can't both be 0.")]
    [InlineData("it", "errors.noRequiredHits", "I colpi di base e i colpi per livello di difficoltà non possono essere entrambi 0.")]
    [InlineData("en", "errors.hackingTimeTooShort", "A level 1 hacker needs at least 10 seconds. Raise the duration base or the duration per hacking level.")]
    [InlineData("it", "errors.hackingTimeTooShort", "Un hacker di livello 1 ha bisogno di almeno 10 secondi. Aumenta la durata di base o la durata per livello di hacking.")]
    [InlineData("en", "errors.invalidHackingSetting", "A hacking setting is outside its limits. Check the values and try again.")]
    [InlineData("it", "errors.invalidHackingSetting", "Un'impostazione di hacking è fuori dai limiti. Controlla i valori e riprova.")]
    public async Task SaveRefusedByTheServerIsExplained(string locale, string code, string message)
    {
        var api = new FakeGameSettingsApi { NextSaveFailure = new ManagementApiException(code, HttpStatusCode.BadRequest) };
        var screen = await LoadedScreenAsync(api, locale: locale);
        var section = screen.Sections[^1];
        Number(section, HitsBase).Text = "0";

        await section.SaveCommand.ExecuteAsync();

        Assert.Equal(message, screen.StatusMessage);
    }

    [Fact]
    public async Task OnlyTheHackingSectionHasAPreview()
    {
        var screen = await LoadedScreenAsync(new FakeGameSettingsApi());

        Assert.Equal([false, false, false, true], screen.Sections.Select(section => section.HasPreview));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreviewShowsWhatTheSavedValuesGive(bool canWrite)
    {
        var section = await LoadedAsync(new FakeGameSettingsApi { CanWrite = canWrite });

        Assert.Equal(
            [
                new HackingPreviewRow("1", "5", "2 min", "56 s", "90", "30 s", "2 min 30 s", "12 min 30 s"),
                new HackingPreviewRow("2", "6", "4 min", "1 min 8 s", "180", "1 min", "5 min", "25 min")
            ],
            section.Preview!.Rows);
    }

    [Fact]
    public async Task PreviewFollowsAnEditThatIsNotSaved()
    {
        var section = await LoadedAsync(new FakeGameSettingsApi());

        Number(section, HitsBase).Text = "10";

        Assert.Equal(["11", "12"], section.Preview!.Rows.Select(row => row.Hits));
    }

    [Fact]
    public async Task PreviewGoesBackWhenTheEditIsDiscarded()
    {
        var section = await LoadedAsync(new FakeGameSettingsApi());
        Number(section, HitsBase).Text = "10";

        await section.DiscardCommand.ExecuteAsync();

        Assert.Equal(["5", "6"], section.Preview!.Rows.Select(row => row.Hits));
    }

    [Theory]
    [InlineData("en", "Correct the values above to see the table.")]
    [InlineData("it", "Correggi i valori qui sopra per vedere la tabella.")]
    public async Task InvalidNumberHidesThePreviewAndSaysWhy(string locale, string message)
    {
        var section = await LoadedAsync(new FakeGameSettingsApi(), locale: locale);

        Number(section, HitsBase).Text = "x";

        Assert.Equal((false, message), (section.Preview!.HasRows, section.Preview.Message));
    }

    [Fact]
    public async Task ValuesTheServerRefusesAreExplainedInThePreview()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        api.NextPreviewFailure = new ManagementApiException("errors.noRequiredHits", HttpStatusCode.BadRequest);

        Number(section, HitsBase).Text = "0";

        Assert.Equal((false, "Hits base and hits per difficulty level can't both be 0."),
            (section.Preview!.HasRows, section.Preview.Message));
    }

    [Fact]
    public async Task PreviewReturnsAfterACorrection()
    {
        var section = await LoadedAsync(new FakeGameSettingsApi());
        Number(section, HitsBase).Text = "x";

        Number(section, HitsBase).Text = "4";

        Assert.Equal((true, null), (section.Preview!.HasRows, section.Preview.Message));
    }

    [Fact]
    public async Task ServerThatCannotBeReachedIsExplainedInThePreview()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        api.NextPreviewFailure = new HttpRequestException("Lost");

        Number(section, HitsBase).Text = "10";

        Assert.Equal(new JsonLocalizer(new LocalizationCatalog()).Translate("app.connectionError", "en"), section.Preview!.Message);
    }

    [Fact]
    public async Task EndedSessionIsReportedByThePreview()
    {
        var api = new FakeGameSettingsApi();
        var screen = await LoadedScreenAsync(api);
        var hasExpired = false;
        screen.SessionExpired += (_, _) => hasExpired = true;
        api.NextPreviewFailure = new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized);

        Number(screen.Sections[^1], HitsBase).Text = "10";

        Assert.True(hasExpired);
    }

    [Fact]
    public async Task EditingGoesOnWhileThePreviewIsUnderWay()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        api.PreviewGate = new TaskCompletionSource();

        Number(section, HitsBase).Text = "10";

        Assert.True(section.CanEdit);
    }

    [Fact]
    public async Task TableIsMarkedWhileItsAnswerIsUnderWay()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        api.PreviewGate = new TaskCompletionSource();

        Number(section, HitsBase).Text = "10";

        Assert.True(section.Preview!.IsUpdating);
    }

    [Fact]
    public async Task TableStaysMarkedUntilTheLatestAnswer()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        var first = api.PreviewGate = new TaskCompletionSource();
        Number(section, HitsBase).Text = "10";
        Number(section, HitsBase).Text = "20";
        api.PreviewGate = new TaskCompletionSource();

        first.SetResult();

        Assert.True(section.Preview!.IsUpdating);
    }

    [Fact]
    public async Task MarkGoesAwayWithTheLatestAnswer()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        var gate = api.PreviewGate = new TaskCompletionSource();
        Number(section, HitsBase).Text = "10";

        gate.SetResult();

        Assert.False(section.Preview!.IsUpdating);
    }

    [Fact]
    public async Task InvalidNumberIsExplainedWhileAnAnswerIsUnderWay()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        api.PreviewGate = new TaskCompletionSource();
        Number(section, HitsBase).Text = "10";

        Number(section, HitsBase).Text = "x";

        Assert.Equal((false, false, "Correct the values above to see the table."),
            (section.Preview!.HasRows, section.Preview.IsUpdating, section.Preview.Message));
    }

    [Fact]
    public async Task LateAnswerNeverReplacesTheReasonForAnInvalidNumber()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        var gate = api.PreviewGate = new TaskCompletionSource();
        Number(section, HitsBase).Text = "10";
        Number(section, HitsBase).Text = "x";

        gate.SetResult();

        Assert.False(section.Preview!.HasRows);
    }

    [Fact]
    public async Task LateAnswerNeverReplacesTheLatestValues()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        var gate = api.PreviewGate = new TaskCompletionSource();
        Number(section, HitsBase).Text = "10";
        Number(section, HitsBase).Text = "20";
        api.PreviewGate = null;

        gate.SetResult();

        Assert.Equal(["21", "22"], section.Preview!.Rows.Select(row => row.Hits));
    }

    [Fact]
    public async Task QuickTypingAsksOnlyForTheLatestValues()
    {
        var api = new FakeGameSettingsApi();
        var section = await LoadedAsync(api);
        var gate = api.PreviewGate = new TaskCompletionSource();
        var before = api.PreviewCount;
        foreach (var text in new[] { "10", "11", "12", "13" })
        {
            Number(section, HitsBase).Text = text;
        }

        api.PreviewGate = null;
        gate.SetResult();

        Assert.Equal(2, api.PreviewCount - before);
    }

    [Fact]
    public async Task LanguageChangeRelabelsThePreview()
    {
        var screen = await LoadedScreenAsync(new FakeGameSettingsApi());

        screen.Locale = "it";

        var preview = screen.Sections[^1].Preview!;
        Assert.Equal(["Che cosa danno questi valori", "Livello", "Colpi", "Attesa", "Tempo", "Tasti", "Tempo minimo",
                "Cartella, 10 file", "Cartella, 50 file"],
            [preview.Heading, preview.LevelHeading, preview.HitsHeading, preview.CooldownHeading, preview.DurationHeading,
                preview.KeysHeading, preview.ShortestTimeHeading, preview.SmallFolderHeading, preview.LargeFolderHeading]);
    }

    private static NumberRowViewModel Number(GameSettingsSectionViewModel section, string setting) =>
        (NumberRowViewModel)section.Rows.Single(row => row.Name == setting);

    private static SwitchRowViewModel ShowLevels(GameSettingsSectionViewModel section) =>
        (SwitchRowViewModel)section.Rows.Single(row => row.Name == "showLevelsToHackers");

    private static async Task<GameSettingsSectionViewModel> LoadedAsync(FakeGameSettingsApi api, string locale = "en") =>
        (await LoadedScreenAsync(api, locale)).Sections[^1];

    private static async Task<GameSettingsScreenViewModel> LoadedScreenAsync(FakeGameSettingsApi api, string locale = "en")
    {
        var screen = new GameSettingsScreenViewModel(api, new JsonLocalizer(new LocalizationCatalog()),
            new FakeGameSettingsDialogs(), "http://localhost:5000/api", locale, FakeGameSettingsApi.SettingsHref);
        await screen.LoadAsync();
        return screen;
    }
}
