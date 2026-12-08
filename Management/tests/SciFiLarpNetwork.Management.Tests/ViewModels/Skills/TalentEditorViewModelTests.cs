using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

public sealed class TalentEditorViewModelTests
{
    [Fact]
    public async Task NewTalentSendsEveryChosenPrerequisite()
    {
        var api = new FakeCatalogApi();
        var vulcan = api.AddSpecies("Vulcan");
        api.AddSpecies("Human");
        var pilot = api.AddCharacterType("Pilot");
        var logic = api.AddTalent("Logic");
        var dialogs = new FakeCatalogDialogs
        {
            OnTalentEditor = editor =>
            {
                editor.Name = "Mind meld";
                editor.Species.Single(option => option.Title == "Vulcan").IsSelected = true;
                editor.CharacterTypes.Single().IsSelected = true;
                editor.Prerequisites.AddGroupCommand.Execute(null);
                var group = editor.Prerequisites.Groups[0];
                group.SelectedCandidate = group.Candidates.Single();
                group.AddMemberCommand.Execute(null);
                return editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadAsync(api, dialogs);

        await catalog.NewTalentCommand.ExecuteAsync();

        var body = JsonDocument.Parse(api.Submissions.Single().Body!).RootElement;
        Assert.Equal(
            new { Species = vulcan.Id, CharacterType = pilot.Id, Prerequisite = logic.Id },
            new
            {
                Species = body.GetProperty("speciesIds").EnumerateArray().Single().GetGuid(),
                CharacterType = body.GetProperty("characterTypeIds").EnumerateArray().Single().GetGuid(),
                Prerequisite = body.GetProperty("prerequisiteGroups")[0].EnumerateArray().Single().GetGuid()
            });
    }

    [Fact]
    public async Task NewTalentOffersOnlyEntriesThatAreNotArchived()
    {
        var api = new FakeCatalogApi();
        api.AddSpecies("Vulcan");
        api.AddSpecies("Romulan", isArchived: true);
        api.AddCharacterType("Pilot", isArchived: true);
        var dialogs = new FakeCatalogDialogs();
        var catalog = await LoadAsync(api, dialogs);

        await catalog.NewTalentCommand.ExecuteAsync();

        Assert.Equal(
            new { Species = "Vulcan", CharacterTypes = "", NoCharacterTypes = true, NoSpecies = false },
            new
            {
                Species = string.Join(',', dialogs.LastTalentEditor!.Species.Select(option => option.Title)),
                CharacterTypes = string.Join(',', dialogs.LastTalentEditor.CharacterTypes.Select(option => option.Title)),
                NoCharacterTypes = dialogs.LastTalentEditor.HasNoCharacterTypes,
                NoSpecies = dialogs.LastTalentEditor.HasNoSpecies
            });
    }

    [Fact]
    public async Task EditTalentStartsFromTheSavedPrerequisites()
    {
        var api = new FakeCatalogApi();
        var romulan = api.AddSpecies("Romulan", isArchived: true);
        api.AddSpecies("Vulcan");
        var pilot = api.AddCharacterType("Pilot");
        var logic = api.AddTalent("Logic");
        var calm = api.AddTalent("Calm");
        var meld = api.AddTalent("Mind meld");
        meld.SpeciesIds = [romulan.Id];
        meld.CharacterTypeIds = [pilot.Id];
        meld.PrerequisiteGroups = [[logic.Id, calm.Id]];
        var dialogs = new FakeCatalogDialogs();
        var catalog = await LoadWithSelectedTalentAsync(api, dialogs, "Mind meld");

        await catalog.EditTalentCommand.ExecuteAsync();

        var editor = dialogs.LastTalentEditor!;
        Assert.Equal(
            new
            {
                Species = "Romulan (Archived)+,Vulcan-",
                CharacterTypes = "Pilot+",
                Groups = "Group 1: any one of Logic, Calm",
                Candidates = "Calm,Logic",
                Warning = (string?)"These prerequisites are archived: Romulan"
            },
            new
            {
                Species = string.Join(',', editor.Species.Select(Ticked)),
                CharacterTypes = string.Join(',', editor.CharacterTypes.Select(Ticked)),
                Groups = string.Join(';', editor.Prerequisites.Groups.Select(group =>
                    $"{group.Heading} {string.Join(", ", group.Members.Select(member => member.Candidate.Name))}")),
                Candidates = string.Join(',', editor.Prerequisites.Candidates.Select(candidate => candidate.Name).Order(StringComparer.Ordinal)),
                Warning = editor.ArchivedPrerequisiteWarning
            });
    }

    [Fact]
    public async Task UntickingTheArchivedSpeciesClearsTheWarning()
    {
        var api = new FakeCatalogApi();
        var romulan = api.AddSpecies("Romulan", isArchived: true);
        api.AddTalent("Mind meld").SpeciesIds = [romulan.Id];
        var dialogs = new FakeCatalogDialogs();
        var catalog = await LoadWithSelectedTalentAsync(api, dialogs, "Mind meld");
        await catalog.EditTalentCommand.ExecuteAsync();

        dialogs.LastTalentEditor!.Species.Single().IsSelected = false;

        Assert.False(dialogs.LastTalentEditor.HasArchivedPrerequisiteWarning);
    }

    [Fact]
    public async Task AddingAnArchivedTalentPrerequisiteShowsTheWarning()
    {
        var api = new FakeCatalogApi();
        api.AddTalent("Old ways", isArchived: true);
        var dialogs = new FakeCatalogDialogs();
        var catalog = await LoadAsync(api, dialogs);
        await catalog.NewTalentCommand.ExecuteAsync();
        var editor = dialogs.LastTalentEditor!;
        editor.Prerequisites.AddGroupCommand.Execute(null);
        var group = editor.Prerequisites.Groups[0];
        group.SelectedCandidate = group.Candidates.Single();

        group.AddMemberCommand.Execute(null);

        Assert.Equal("These prerequisites are archived: Old ways", editor.ArchivedPrerequisiteWarning);
    }

    [Fact]
    public async Task DialogTextsAreLocalizedWithAgreeingArchivedTags()
    {
        var api = new FakeCatalogApi();
        var romulan = api.AddSpecies("Romulani", isArchived: true);
        var pilot = api.AddCharacterType("Pilota", isArchived: true);
        var meld = api.AddTalent("Fusione mentale");
        meld.SpeciesIds = [romulan.Id];
        meld.CharacterTypeIds = [pilot.Id];
        var dialogs = new FakeCatalogDialogs();
        var catalog = await LoadWithSelectedTalentAsync(api, dialogs, "Fusione mentale", "it");

        await catalog.EditTalentCommand.ExecuteAsync();

        var editor = dialogs.LastTalentEditor!;
        Assert.Equal(
            new
            {
                Species = "Specie richieste",
                CharacterTypes = "Tipi di personaggio richiesti",
                Prerequisites = "Attitudini richieste",
                AddGroup = "Aggiungi gruppo",
                SpeciesOption = "Romulani (Archiviata)",
                CharacterTypeOption = "Pilota (Archiviato)"
            },
            new
            {
                Species = editor.SpeciesLabel,
                CharacterTypes = editor.CharacterTypesLabel,
                Prerequisites = editor.PrerequisitesLabel,
                AddGroup = editor.Prerequisites.AddGroupLabel,
                SpeciesOption = editor.Species.Single().Title,
                CharacterTypeOption = editor.CharacterTypes.Single().Title
            });
    }

    private static string Ticked(SelectableOption option) => option.Title + (option.IsSelected ? "+" : "-");

    private static async Task<TalentCatalogViewModel> LoadAsync(FakeCatalogApi api, FakeCatalogDialogs dialogs, string locale = "en")
    {
        var catalog = new TalentCatalogViewModel(api, new JsonLocalizer(), dialogs, "http://localhost:5000/api", locale,
            FakeCatalogApi.TalentsHref);
        await catalog.LoadAsync();
        return catalog;
    }

    private static async Task<TalentCatalogViewModel> LoadWithSelectedTalentAsync(
        FakeCatalogApi api,
        FakeCatalogDialogs dialogs,
        string name,
        string locale = "en")
    {
        var catalog = await LoadAsync(api, dialogs, locale);
        catalog.SelectedTalent = catalog.Talents.Single(talent => talent.Name == name);
        return catalog;
    }
}
