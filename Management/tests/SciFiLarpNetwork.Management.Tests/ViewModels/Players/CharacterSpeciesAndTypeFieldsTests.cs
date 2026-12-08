using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

public sealed class CharacterSpeciesAndTypeFieldsTests
{
    [Fact]
    public async Task NewCharacterDialogSuggestsSpeciesAndCharacterTypesThatAreNotArchived()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.AddSpecies("Vulcan");
        api.AddSpecies("Romulan", isArchived: true);
        api.AddCharacterType("Pilot");
        api.AddCharacterType("Smuggler", isArchived: true);
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        var editor = dialogs.LastCharacterEditor!;
        Assert.Equal(
            new { Species = "Vulcan", CharacterTypes = "Pilot", Label = "Character type" },
            new
            {
                Species = string.Join(',', editor.SpeciesSuggestions),
                CharacterTypes = string.Join(',', editor.CharacterTypeSuggestions),
                Label = editor.CharacterTypeLabel
            });
    }

    [Fact]
    public async Task EditShowsTheSpeciesAndTypeAndSendsTheTypedNames()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Species = api.AddSpecies("Bajoran");
        kira.CharacterType = api.AddCharacterType("Pilot");
        api.AddSpecies("Vulcan");
        string? shown = null;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor =>
            {
                shown = $"{editor.Species}/{editor.CharacterType}/{string.Join(',', editor.SpeciesSuggestions)}";
                editor.Species = "Trill";
                editor.CharacterType = "";
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        await EditFirstCharacterAsync(api, dialogs);

        var update = JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == "update-character").Body!).RootElement;
        Assert.Equal(
            new { Shown = (string?)"Bajoran/Pilot/Bajoran,Vulcan", Species = (string?)"Trill", CharacterType = JsonValueKind.Null, HasType = false },
            new
            {
                Shown = shown,
                Species = update.GetProperty("species").GetString(),
                CharacterType = update.GetProperty("characterType").ValueKind,
                HasType = update.TryGetProperty("type", out _)
            });
    }

    [Fact]
    public async Task SaveSendsTheShownEntryWhileItsNameIsUnchanged()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Species = api.AddSpecies("Bajoran");
        kira.CharacterType = api.AddCharacterType("Pilot");
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor =>
            {
                editor.CharacterType = "Smuggler";
                return editor.SaveCommand.ExecuteAsync();
            }
        };

        await EditFirstCharacterAsync(api, dialogs);

        var update = JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == "update-character").Body!).RootElement;
        Assert.Equal(
            (kira.Species.Id.ToString(), JsonValueKind.Null),
            (update.GetProperty("speciesEntryId").GetString(), update.GetProperty("characterTypeEntryId").ValueKind));
    }

    [Fact]
    public async Task RefusedSaveListsTheNamesTheServerGives()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        api.SubmitFailures["update-character"] = new ManagementApiException("errors.baselineTalentInUse", HttpStatusCode.Conflict,
            new Dictionary<string, IReadOnlyList<string>> { ["affected"] = ["Mind meld", "Nerve pinch"] });
        var dialogs = new FakePlayerDialogs { OnCharacterEditor = editor => editor.SaveCommand.ExecuteAsync() };

        await EditFirstCharacterAsync(api, dialogs);

        var editor = dialogs.LastCharacterEditor!;
        Assert.Equal(
            new
            {
                Error = (string?)new JsonLocalizer().TranslateApiError("errors.baselineTalentInUse", "en"),
                Names = (string?)"Affected: Mind meld, Nerve pinch",
                Saved = false
            },
            new { Error = editor.ErrorMessage, Names = editor.AffectedNames, Saved = editor.IsSaved });
    }

    [Fact]
    public async Task SavingAgainClearsTheNamesOfTheLastRefusal()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        api.SubmitFailures["update-character"] = new ManagementApiException("errors.baselineTalentInUse", HttpStatusCode.Conflict,
            new Dictionary<string, IReadOnlyList<string>> { ["affected"] = ["Mind meld"] });
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                await editor.SaveCommand.ExecuteAsync();
                await editor.SaveCommand.ExecuteAsync();
            }
        };

        await EditFirstCharacterAsync(api, dialogs);

        Assert.Equal((false, true), (dialogs.LastCharacterEditor!.HasAffectedNames, dialogs.LastCharacterEditor.IsSaved));
    }

    [Fact]
    public async Task ItalianDialogNamesTheCharacterTypeField()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var dialogs = new FakePlayerDialogs();

        await EditFirstCharacterAsync(api, dialogs, "it");

        Assert.Equal(("Specie", "Tipo di personaggio"), (dialogs.LastCharacterEditor!.SpeciesLabel, dialogs.LastCharacterEditor.CharacterTypeLabel));
    }

    private static async Task<PlayerRosterViewModel> EditFirstCharacterAsync(FakePlayerApi api, FakePlayerDialogs dialogs, string locale = "en")
    {
        var roster = await LoadedRosterAsync(api, dialogs, locale);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];
        await roster.EditCharacterCommand.ExecuteAsync();
        return roster;
    }

    private static async Task<PlayerRosterViewModel> LoadedRosterAsync(FakePlayerApi api, FakePlayerDialogs dialogs, string locale = "en")
    {
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", locale, FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        return roster;
    }
}
