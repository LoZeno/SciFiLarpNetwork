using System.Text.Json;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Conditions;

public sealed class ConditionCatalogViewModelTests
{
    [Fact]
    public async Task ActiveConditionsAreListedByNameWithTheSelectedDescription()
    {
        var api = new FakeConditionApi();
        api.AddCondition("Rash", "Itches");
        api.AddCondition("Fever", "Feels weak");
        api.AddCondition("Blight", isArchived: true);

        var catalog = await LoadedCatalogAsync(api);
        catalog.SelectedEntry = catalog.Entries[0];

        Assert.Equal(("Fever, Rash", "Feels weak"),
            (string.Join(", ", catalog.Entries.Select(entry => entry.DisplayName)), catalog.SelectedDescription));
    }

    [Fact]
    public async Task ShowingArchivedConditionsTagsThem()
    {
        var api = new FakeConditionApi();
        api.AddCondition("Blight", isArchived: true);
        var catalog = await LoadedCatalogAsync(api);

        catalog.ShowArchived = true;

        Assert.Equal(["Blight (Archived)"], catalog.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task NewConditionIsCreatedWithItsNameAndDescription()
    {
        var api = new FakeConditionApi();
        var dialogs = new FakeConditionDialogs
        {
            OnEditor = async editor =>
            {
                editor.Name = "Fever";
                editor.Description = "Feels weak";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadedCatalogAsync(api, dialogs);

        await catalog.NewCommand.ExecuteAsync();

        Assert.Equal(("New condition", """{"name":"Fever","description":"Feels weak","sampleCodes":[]}""", "Fever", true),
            (dialogs.LastEditor!.Title, api.Submissions.Single().Body,
                string.Join(", ", catalog.Entries.Select(entry => entry.Name)), catalog.IsChanged));
    }

    [Fact]
    public async Task DuplicateNameKeepsTheEditorOpenWithTheError()
    {
        var api = new FakeConditionApi();
        api.AddCondition("Fever");
        var dialogs = new FakeConditionDialogs
        {
            OnEditor = async editor =>
            {
                editor.Name = "FEVER";
                editor.Description = "Again";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadedCatalogAsync(api, dialogs);

        await catalog.NewCommand.ExecuteAsync();

        Assert.Equal(("This name is already used.", false, 1),
            (dialogs.LastEditor!.ErrorMessage, dialogs.LastEditor.IsSaved, api.ConditionList.Count));
    }

    [Fact]
    public async Task EditingSendsTheShownVersionWithTheNewDetails()
    {
        var api = new FakeConditionApi();
        api.AddCondition("Fever", "Feels weak");
        var dialogs = new FakeConditionDialogs
        {
            OnEditor = async editor =>
            {
                editor.Description = "Feels very weak";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadedCatalogAsync(api, dialogs);
        catalog.SelectedEntry = catalog.Entries[0];

        await catalog.EditCommand.ExecuteAsync();

        Assert.Equal(("Edit condition", """{"version":1,"name":"Fever","description":"Feels very weak","sampleCodes":[]}""", "Feels very weak"),
            (dialogs.LastEditor!.Title, api.Submissions.Single().Body, catalog.SelectedDescription));
    }

    [Fact]
    public async Task ArchivingAConditionAsksFirst()
    {
        var api = new FakeConditionApi();
        var fever = api.AddCondition("Fever");
        var dialogs = new FakeConditionDialogs { ConfirmResult = false };
        var catalog = await LoadedCatalogAsync(api, dialogs);
        catalog.SelectedEntry = catalog.Entries[0];

        await catalog.ToggleArchivedCommand.ExecuteAsync();

        Assert.Equal(("Archive the condition “Fever”? Characters that have it keep it.", false, false),
            (dialogs.Confirmations.Single().Message, fever.IsArchived, catalog.IsChanged));
    }

    [Fact]
    public async Task UnarchivingAnArchivedConditionRestoresIt()
    {
        var api = new FakeConditionApi();
        var blight = api.AddCondition("Blight", isArchived: true);
        var dialogs = new FakeConditionDialogs();
        var catalog = await LoadedCatalogAsync(api, dialogs);
        catalog.ShowArchived = true;
        catalog.SelectedEntry = catalog.Entries[0];

        await catalog.ToggleArchivedCommand.ExecuteAsync();

        Assert.Equal(("Unarchive the condition “Blight”?", false, "Blight"),
            (dialogs.Confirmations.Single().Message, blight.IsArchived,
                string.Join(", ", catalog.Entries.Select(entry => entry.DisplayName))));
    }

    [Fact]
    public async Task ReaderCanBrowseButNotChange()
    {
        var api = new FakeConditionApi { CanWrite = false };
        api.AddCondition("Fever");
        var catalog = await LoadedCatalogAsync(api);
        catalog.SelectedEntry = catalog.Entries[0];

        Assert.Equal((false, false, false, false),
            (catalog.CanWrite, catalog.NewCommand.CanExecute(null), catalog.EditCommand.CanExecute(null),
                catalog.ToggleArchivedCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ItalianArchivedTagIsFeminine()
    {
        var api = new FakeConditionApi();
        api.AddCondition("Febbre", isArchived: true);
        var catalog = await LoadedCatalogAsync(api, locale: "it");

        catalog.ShowArchived = true;

        Assert.Equal(("Catalogo delle condizioni", "Nuova condizione", "Febbre (Archiviata)"),
            (catalog.Title, catalog.NewLabel, catalog.Entries.Single().DisplayName));
    }

    private static async Task<ConditionCatalogViewModel> LoadedCatalogAsync(
        FakeConditionApi api, FakeConditionDialogs? dialogs = null, string locale = "en")
    {
        var resolvedDialogs = dialogs ?? new FakeConditionDialogs();
        var screen = await ConditionScreenViewModelTests.LoadedScreenAsync(api, resolvedDialogs, locale);
        await screen.CatalogCommand.ExecuteAsync();
        return resolvedDialogs.LastCatalog!;
    }
}
