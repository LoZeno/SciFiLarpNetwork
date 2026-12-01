using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Substances;

public sealed class SubstanceTypeCatalogViewModelTests
{
    [Fact]
    public async Task TypesAreListedWithTheirRoles()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Stim", "drug");
        api.AddType("Salt", "ingredient");

        var catalog = await LoadedCatalogAsync(api);

        Assert.Equal(["Salt (Ingredient)", "Stim (Drug)"], catalog.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task ShowingArchivedTypesTagsThem()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Old", "toxin", isArchived: true);
        var catalog = await LoadedCatalogAsync(api);

        catalog.ShowArchived = true;

        Assert.Equal(["Old (Toxin) (Archived)"], catalog.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task NewTypeOffersEveryRole()
    {
        var dialogs = new FakeSubstanceDialogs();
        var catalog = await LoadedCatalogAsync(new FakeSubstanceApi(), dialogs);

        await catalog.NewCommand.ExecuteAsync();

        Assert.Equal(["Ingredient", "Medicine", "Toxin", "Drug"], dialogs.LastTypeEditor!.Roles.Select(role => role.Name));
    }

    [Fact]
    public async Task NewTypeIsCreatedWithItsRole()
    {
        var api = new FakeSubstanceApi();
        var dialogs = new FakeSubstanceDialogs
        {
            OnTypeEditor = async editor =>
            {
                editor.Name = "Stim";
                editor.SelectedRole = editor.Roles.Single(role => role.Value == "drug");
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadedCatalogAsync(api, dialogs);

        await catalog.NewCommand.ExecuteAsync();

        Assert.Equal(["Stim (Drug)"], catalog.Entries.Select(entry => entry.DisplayName));
    }

    [Fact]
    public async Task NewTypeWithoutARoleSendsNothing()
    {
        var api = new FakeSubstanceApi();
        var dialogs = new FakeSubstanceDialogs
        {
            OnTypeEditor = async editor =>
            {
                editor.Name = "Stim";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadedCatalogAsync(api, dialogs);

        await catalog.NewCommand.ExecuteAsync();

        Assert.Equal(("Choose a role: ingredient, medicine, toxin or drug.", 0),
            (dialogs.LastTypeEditor!.ErrorMessage, api.Submissions.Count));
    }

    [Fact]
    public async Task RenameSendsOnlyTheNameAndOffersNoRole()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Stim", "drug");
        var dialogs = new FakeSubstanceDialogs
        {
            OnTypeEditor = async editor =>
            {
                editor.Name = "Booster";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var catalog = await LoadedCatalogAsync(api, dialogs);
        catalog.SelectedEntry = catalog.Entries[0];

        await catalog.RenameCommand.ExecuteAsync();

        var body = JsonDocument.Parse(api.Submissions.Single().Body!).RootElement;
        Assert.Equal((false, false, "Booster"),
            (dialogs.LastTypeEditor!.ChoosesRole, body.TryGetProperty("role", out _), body.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task ArchivingATypeAsksFirst()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Stim", "drug");
        var dialogs = new FakeSubstanceDialogs { ConfirmResult = false };
        var catalog = await LoadedCatalogAsync(api, dialogs);
        catalog.SelectedEntry = catalog.Entries[0];

        await catalog.ToggleArchivedCommand.ExecuteAsync();

        Assert.Equal(("Archive “Stim”? Substances keep it, but new substances cannot use it.", false),
            (dialogs.LastConfirmation!.Message, api.Types[0].IsArchived));
    }

    [Fact]
    public async Task ItalianLabelsAgreeWithTipo()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Vecchio", "toxin", isArchived: true);
        var catalog = await LoadedCatalogAsync(api, locale: "it");

        catalog.ShowArchived = true;

        Assert.Equal(("Nuovo tipo di sostanza", "Mostra archiviati", "Vecchio (Tossina) (Archiviato)"),
            (catalog.NewLabel, catalog.ShowArchivedLabel, catalog.Entries.Single().DisplayName));
    }

    [Fact]
    public async Task ManageTypesOpensTheCatalogFromTheScreen()
    {
        var api = new FakeSubstanceApi();
        var dialogs = new FakeSubstanceDialogs();
        var screen = new SubstanceScreenViewModel(api, new JsonLocalizer(), dialogs, "http://localhost:5000/api", "en",
            FakeSubstanceApi.SubstancesHref);
        await screen.LoadAsync();

        await screen.ManageTypesCommand.ExecuteAsync();

        Assert.Equal("Substance types", dialogs.LastTypeCatalog!.Title);
    }

    private static async Task<SubstanceTypeCatalogViewModel> LoadedCatalogAsync(FakeSubstanceApi api,
        FakeSubstanceDialogs? dialogs = null, string locale = "en")
    {
        var resolvedDialogs = dialogs ?? new FakeSubstanceDialogs();
        var screen = new SubstanceScreenViewModel(api, new JsonLocalizer(), resolvedDialogs, "http://localhost:5000/api", locale,
            FakeSubstanceApi.SubstancesHref);
        await screen.LoadAsync();
        await screen.ManageTypesCommand.ExecuteAsync();
        return resolvedDialogs.LastTypeCatalog!;
    }
}
