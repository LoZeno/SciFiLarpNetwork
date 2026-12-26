using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Substances;

public sealed class SubstanceScreenViewModelTests
{
    [Fact]
    public async Task LoadListsSubstancesWithTheirType()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote", api.AddType("Serum", "medicine"));

        var screen = await LoadedScreenAsync(api);

        Assert.Equal(["Antidote — Serum"], screen.Substances.Select(substance => substance.DisplayName));
    }

    [Fact]
    public async Task ShowingArchivedSubstancesTagsThem()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Old serum", isArchived: true);
        var screen = await LoadedScreenAsync(api);

        screen.ShowArchived = true;

        Assert.Equal(["Old serum (Archived) — Cure"], screen.Substances.Select(substance => substance.DisplayName));
    }

    [Fact]
    public async Task TypeFilterOffersAllTypesFirstWithTheirRoles()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Stim", "drug");
        api.AddType("Salt", "ingredient");
        api.AddType("Old", "toxin", isArchived: true);

        var screen = await LoadedScreenAsync(api);

        Assert.Equal(["All types", "Salt (Ingredient)", "Stim (Drug)"], screen.TypeFilters.Select(choice => choice.Name));
    }

    [Fact]
    public async Task ChoosingATypeListsOnlyThatType()
    {
        var api = new FakeSubstanceApi();
        var stim = api.AddType("Stim", "drug");
        api.AddSubstance("Antidote");
        api.AddSubstance("Rush", stim);
        var screen = await LoadedScreenAsync(api);

        screen.SelectedTypeFilter = screen.TypeFilters.Single(choice => choice.Id == stim.Id);

        Assert.Equal(["Rush"], screen.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task SearchListsMatchingSubstances()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        api.AddSubstance("Poison");
        var screen = await LoadedScreenAsync(api);
        screen.Search = "pois";

        await screen.SearchCommand.ExecuteAsync();

        Assert.Equal(["Poison"], screen.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task NextShowsTheFollowingPage()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Alpha");
        api.AddSubstance("Beta");
        api.AddSubstance("Gamma");
        var screen = await LoadedScreenAsync(api);

        await screen.NextCommand.ExecuteAsync();

        Assert.Equal(["Gamma"], screen.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task ChangingTheSearchStartsAgainFromTheFirstPage()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Alpha");
        api.AddSubstance("Beta");
        api.AddSubstance("Gamma");
        var screen = await LoadedScreenAsync(api);
        await screen.NextCommand.ExecuteAsync();
        screen.Search = "a";

        await screen.SearchCommand.ExecuteAsync();

        Assert.Equal(["Alpha", "Beta"], screen.Substances.Select(substance => substance.Name));
    }

    [Fact]
    public async Task SelectingASubstanceShowsItsDetails()
    {
        var api = new FakeSubstanceApi();
        var poison = api.AddSubstance("Poison", api.AddType("Nerve agent", "toxin"));
        poison.UseMode = "inhalation";
        poison.Efficacy = 7;
        poison.Cost = 40;
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Substances[0]);

        Assert.Equal(("Poison", "Nerve agent", "Toxin", "Common", "Inhalation", "7", "40"),
            (screen.DetailName, screen.DetailType, screen.DetailRole, screen.DetailRarity, screen.DetailUseMode, screen.DetailEfficacy,
                screen.DetailCost));
    }

    [Fact]
    public async Task SelectingASubstanceListsItsRecipe()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddSubstance("Antidote").Ingredients.Add((salt.Id, 2));
        var screen = await LoadedScreenAsync(api);

        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");

        Assert.Equal(["2 × Salt"], screen.Ingredients.Select(ingredient => ingredient.DisplayName));
    }

    [Fact]
    public async Task IngredientHasNoRecipeToChange()
    {
        var api = new FakeSubstanceApi();
        api.AddIngredient("Salt");
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Substances[0]);

        Assert.Equal((false, false), (screen.HasRecipe, screen.AddIngredientCommand.CanExecute(null)));
    }

    [Fact]
    public async Task MedicineRecipeCanBeChanged()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Substances[0]);

        Assert.Equal((true, true), (screen.HasRecipe, screen.AddIngredientCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ReaderSeesNoWriteCommands()
    {
        var api = new FakeSubstanceApi { CanWrite = false };
        api.AddSubstance("Antidote");
        var screen = await LoadedScreenAsync(api);

        Select(screen, screen.Substances[0]);

        Assert.Equal((false, false, true), (screen.NewCommand.CanExecute(null), screen.EditCommand.CanExecute(null),
            screen.PreviewCommand.CanExecute(null)));
    }

    [Fact]
    public async Task NewSubstanceStartsWithoutTypeUseModeOrEfficacy()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Serum", "medicine");
        api.AddRarity("Common");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewCommand.ExecuteAsync();

        var editor = dialogs.LastEditor!;
        Assert.Equal((null, null, string.Empty, "Common"),
            (editor.SelectedType, editor.SelectedUseMode, editor.EfficacyText, editor.SelectedRarity?.Name));
    }

    [Fact]
    public async Task SavingANewSubstanceWithoutAUseModeSendsNothing()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Serum", "medicine");
        api.AddRarity("Common");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.Name = "Antidote";
                editor.SelectedType = editor.Types[0];
                editor.EfficacyText = "3";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal(("Choose a use mode.", 0), (dialogs.LastEditor!.ErrorMessage, api.Submissions.Count));
    }

    [Fact]
    public async Task NewSubstanceIsCreatedWithItsDetailsAndRecipe()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddType("Serum", "medicine");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.Name = "Antidote";
                editor.SelectedType = editor.Types.Single(type => type.Name == "Serum (Medicine)");
                editor.SelectedUseMode = editor.UseModes.Single(useMode => useMode.Value == "injection");
                editor.EfficacyText = "4";
                await editor.AddIngredientCommand.ExecuteAsync();
                await editor.SaveCommand.ExecuteAsync();
            },
            OnIngredientEditor = async ingredient =>
            {
                ingredient.QuantityText = "3";
                await ingredient.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewCommand.ExecuteAsync();

        var created = api.Substances.Single(substance => substance.Name == "Antidote");
        Assert.Equal(("injection", 4, "Salt", 3),
            (created.UseMode, created.Efficacy, api.Substances.Single(substance => substance.Id == created.Ingredients[0].SubstanceId).Name,
                created.Ingredients[0].Quantity));
    }

    [Fact]
    public async Task IngredientSearchOffersOnlyIngredients()
    {
        var api = new FakeSubstanceApi();
        api.AddIngredient("Salt");
        api.AddSubstance("Serum");
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");

        await screen.AddIngredientCommand.ExecuteAsync();

        Assert.Equal(["Salt"], dialogs.LastIngredientEditor!.Choices.Select(choice => choice.Name));
    }

    [Fact]
    public async Task IngredientSearchIsNotCutShortByAPageOfOtherSubstances()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote A");
        api.AddSubstance("Antidote B");
        api.AddSubstance("Antidote C");
        api.AddIngredient("Saltpetre");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances[0];

        await screen.AddIngredientCommand.ExecuteAsync();

        Assert.Equal(["Saltpetre"], dialogs.LastIngredientEditor!.Choices.Select(choice => choice.Name));
    }

    [Fact]
    public async Task ChoosingAnIngredientTypeClearsTheRecipeOfANewSubstance()
    {
        var api = new FakeSubstanceApi();
        api.AddIngredient("Salt");
        api.AddType("Serum", "medicine");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.SelectedType = editor.Types.Single(type => type.Name == "Serum (Medicine)");
                await editor.AddIngredientCommand.ExecuteAsync();
                editor.SelectedType = editor.Types.Single(type => type.Role == "ingredient");
            },
            OnIngredientEditor = ingredient => ingredient.SaveCommand.ExecuteAsync()
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal((0, false), (dialogs.LastEditor!.Ingredients.Count, dialogs.LastEditor.EditsRecipe));
    }

    [Fact]
    public async Task EditOffersOnlyTypesOfTheSameRole()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Nerve agent", "toxin");
        api.AddType("Tonic", "medicine");
        api.AddSubstance("Antidote", api.AddType("Serum", "medicine"));
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(["Serum (Medicine)", "Tonic (Medicine)"], dialogs.LastEditor!.Types.Select(type => type.Name));
    }

    [Fact]
    public async Task EditSendsTheChangedDetails()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.Name = "Strong antidote";
                editor.EfficacyText = "9";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(("Strong antidote", 9, "contact"), (api.Substances[0].Name, api.Substances[0].Efficacy, api.Substances[0].UseMode));
    }

    [Fact]
    public async Task CloneStartsWithTheSourceRecipeAndANote()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddSubstance("Antidote").Ingredients.Add((salt.Id, 2));
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal((true, "2 × Salt"), (dialogs.LastEditor!.IsClone, dialogs.LastEditor.Ingredients.Single().DisplayName));
    }

    [Fact]
    public async Task CloneSendsTheSourceAndTheChangedRecipe()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        var source = api.AddSubstance("Antidote");
        source.Ingredients.Add((salt.Id, 2));
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.Name = "Antidote copy";
                editor.SelectedIngredient = editor.Ingredients[0];
                await editor.ChangeQuantityCommand.ExecuteAsync();
                await editor.SaveCommand.ExecuteAsync();
            },
            OnIngredientEditor = async ingredient =>
            {
                ingredient.QuantityText = "5";
                await ingredient.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");

        await screen.CloneCommand.ExecuteAsync();

        var body = JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == "create-substance").Body!).RootElement;
        Assert.Equal((source.Id, 5),
            (body.GetProperty("clonedFromSubstanceId").GetGuid(), body.GetProperty("ingredients")[0].GetProperty("quantity").GetInt32()));
    }

    [Fact]
    public async Task CloneLeavesATypeArchivedSinceUnselected()
    {
        var api = new FakeSubstanceApi();
        api.AddType("Serum", "medicine");
        api.AddSubstance("Antidote", api.AddType("Old serum", "medicine", isArchived: true));
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances.Single());

        await screen.CloneCommand.ExecuteAsync();

        Assert.Null(dialogs.LastEditor!.SelectedType);
    }

    [Fact]
    public async Task CloneLeavesARarityArchivedSinceUnselected()
    {
        var api = new FakeSubstanceApi();
        api.AddRarity("Legendary", isArchived: true);
        api.AddRarity("Common");
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances.Single());

        await screen.CloneCommand.ExecuteAsync();

        Assert.Null(dialogs.LastEditor!.SelectedRarity);
    }

    [Fact]
    public async Task CloneWithoutARarityAsksForOneBeforeSaving()
    {
        var api = new FakeSubstanceApi();
        api.AddRarity("Legendary", isArchived: true);
        api.AddRarity("Common");
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.Name = "Antidote copy";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances.Single());

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal(("Choose a rarity that exists.", 0), (dialogs.LastEditor!.ErrorMessage, api.Submissions.Count));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("100")]
    public async Task DraftRecipeRefusesAQuantityOutOfRange(string quantity)
    {
        var api = new FakeSubstanceApi();
        api.AddIngredient("Salt");
        api.AddType("Serum", "medicine");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.SelectedType = editor.Types.Single(type => type.Name == "Serum (Medicine)");
                await editor.AddIngredientCommand.ExecuteAsync();
            },
            OnIngredientEditor = async ingredient =>
            {
                ingredient.QuantityText = quantity;
                await ingredient.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal(("Enter a quantity from 1 to 99.", 0),
            (dialogs.LastIngredientEditor!.ErrorMessage, dialogs.LastEditor!.Ingredients.Count));
    }

    [Fact]
    public async Task DraftRecipeRefusesAChangedQuantityOutOfRange()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddSubstance("Antidote").Ingredients.Add((salt.Id, 2));
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = async editor =>
            {
                editor.SelectedIngredient = editor.Ingredients[0];
                await editor.ChangeQuantityCommand.ExecuteAsync();
            },
            OnIngredientEditor = async ingredient =>
            {
                ingredient.QuantityText = "100";
                await ingredient.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal(("Enter a quantity from 1 to 99.", "2 × Salt"),
            (dialogs.LastIngredientEditor!.ErrorMessage, dialogs.LastEditor!.Ingredients.Single().DisplayName));
    }

    [Fact]
    public async Task DraftRecipeRefusesA21stIngredient()
    {
        var api = new FakeSubstanceApi();
        var source = api.AddSubstance("Antidote");
        foreach (var number in Enumerable.Range(1, 20))
        {
            source.Ingredients.Add((api.AddIngredient($"Herb {number:00}").Id, 1));
        }

        api.AddIngredient("Saltpetre");
        var dialogs = new FakeSubstanceDialogs
        {
            OnSubstanceEditor = editor => editor.AddIngredientCommand.ExecuteAsync(),
            OnIngredientEditor = async ingredient =>
            {
                ingredient.SearchText = "Saltpetre";
                await ingredient.SearchCommand.ExecuteAsync();
                await ingredient.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal(("A recipe can have at most 20 different ingredients.", 20),
            (dialogs.LastIngredientEditor!.ErrorMessage, dialogs.LastEditor!.Ingredients.Count));
    }

    [Fact]
    public async Task RemovingAnIngredientAsksFirst()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddSubstance("Antidote").Ingredients.Add((salt.Id, 2));
        var dialogs = new FakeSubstanceDialogs { ConfirmResult = false };
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");
        screen.SelectedIngredient = screen.Ingredients[0];

        await screen.RemoveIngredientCommand.ExecuteAsync();

        Assert.Equal(("Remove the ingredient “Salt” from the recipe?", 1),
            (dialogs.LastConfirmation!.Message, api.Substances.Single(substance => substance.Name == "Antidote").Ingredients.Count));
    }

    [Fact]
    public async Task ConfirmedRemovalEmptiesTheRecipe()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddSubstance("Antidote").Ingredients.Add((salt.Id, 2));
        var screen = await LoadedScreenAsync(api);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");
        screen.SelectedIngredient = screen.Ingredients[0];

        await screen.RemoveIngredientCommand.ExecuteAsync();

        Assert.Empty(screen.Ingredients);
    }

    [Fact]
    public async Task ChangedQuantityIsShown()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        api.AddSubstance("Antidote").Ingredients.Add((salt.Id, 2));
        var dialogs = new FakeSubstanceDialogs
        {
            OnIngredientEditor = async ingredient =>
            {
                ingredient.QuantityText = "4";
                await ingredient.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");
        screen.SelectedIngredient = screen.Ingredients[0];

        await screen.ChangeQuantityCommand.ExecuteAsync();

        Assert.Equal(["4 × Salt"], screen.Ingredients.Select(ingredient => ingredient.DisplayName));
    }

    [Theory]
    [InlineData("ingredient", "ingredient-cards.pdf")]
    [InlineData("drug", "substance-cards.pdf")]
    public async Task PreviewOpensTheCardsOfTheRole(string role, string fileName)
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Sample", api.AddType("Kind", role));
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);

        await screen.PreviewCommand.ExecuteAsync();

        Assert.Equal(fileName, dialogs.OpenedPdfs.Single().FileName);
    }

    [Fact]
    public async Task PrintMakesTheRequestedCopiesAfterConfirmation()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);
        screen.CopiesPerSubstanceText = "3";

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(("Print 3 new cards? Each card is a new copy with its own QR code.", 3, 3),
            (dialogs.LastConfirmation!.Message, api.Copies.Count, screen.Copies.Count));
    }

    [Theory]
    [InlineData("en", "1", "Print 1 new card? The card is a new copy with its own QR code.")]
    [InlineData("en", "2", "Print 2 new cards? Each card is a new copy with its own QR code.")]
    [InlineData("it", "1", "Stampare 1 nuovo cartellino? Il cartellino è una nuova copia con il proprio codice QR.")]
    [InlineData("it", "2", "Stampare 2 nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.")]
    public async Task PrintConfirmationFitsTheCardCount(string locale, string copies, string expected)
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs, locale);
        Select(screen, screen.Substances[0]);
        screen.CopiesPerSubstanceText = copies;

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(expected, dialogs.LastConfirmation!.Message);
    }

    [Fact]
    public async Task CopyCountOutsideTheRangeSendsNothing()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Substances[0]);
        screen.CopiesPerSubstanceText = "51";

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(("Enter 1 to 50 copies of each substance.", 0), (screen.StatusMessage, api.Submissions.Count));
    }

    [Fact]
    public async Task PrintIsReportedEvenWhenTheReloadFails()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var screen = await LoadedScreenAsync(api, new FakeSubstanceDialogs());
        Select(screen, screen.Substances[0]);
        api.LoadFailure = new HttpRequestException("offline");

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            "The copies were made and their cards opened. Print the default cards on both sides of the paper, flipped on the long edge."
            + " The details could not be loaded again. Select another entry, then come back to this one.",
            screen.StatusMessage);
    }

    [Fact]
    public async Task PrintedCardsAreOpenedEvenWhenTheReloadFails()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);
        api.LoadFailure = new HttpRequestException("offline");

        await screen.PrintCommand.ExecuteAsync();

        Assert.Single(dialogs.OpenedPdfs);
    }

    [Fact]
    public async Task UnansweredPrintIsResentWithTheSameIdentifier()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        api.SubmitFailures["print-substance-cards"] = new ManagementApiException("errors.serviceUnavailable", HttpStatusCode.ServiceUnavailable);
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Substances[0]);
        await screen.PrintCommand.ExecuteAsync();

        await screen.PrintCommand.ExecuteAsync();

        Assert.Single(api.Submissions.Select(submission => JsonDocument.Parse(submission.Body!).RootElement.GetProperty("printId").GetGuid())
            .Distinct());
    }

    [Fact]
    public async Task MixedSelectionErrorIsShown()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        api.SubmitFailures["preview-substance-cards"] = new ManagementApiException("errors.mixedCardKinds", HttpStatusCode.BadRequest);
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Substances[0]);

        await screen.PreviewCommand.ExecuteAsync();

        Assert.Equal("Ingredients and other substances print on different cards. Print them separately.", screen.StatusMessage);
    }

    [Fact]
    public async Task DeactivatingACopyAsksFirst()
    {
        var api = new FakeSubstanceApi();
        var copy = api.AddCopy(api.AddSubstance("Antidote"));
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);
        screen.SelectedCopy = screen.Copies[0];

        await screen.ToggleCopyActiveCommand.ExecuteAsync();

        Assert.Equal(($"Deactivate the copy {copy.Id:N}? It can no longer be used in the game.", false),
            (dialogs.LastConfirmation!.Message, copy.IsActive));
    }

    [Fact]
    public async Task PrintingTellsToPrintOnBothSides()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Substances[0]);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Contains("on both sides of the paper, flipped on the long edge", screen.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReprintingTellsToPrintOnBothSides()
    {
        var api = new FakeSubstanceApi();
        api.AddCopy(api.AddSubstance("Antidote"));
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Substances[0]);
        screen.SelectedCopies.Add(screen.Copies[0]);

        await screen.ReprintCommand.ExecuteAsync();

        Assert.Contains("on both sides of the paper, flipped on the long edge", screen.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReprintSendsTheSelectedCopies()
    {
        var api = new FakeSubstanceApi();
        var copy = api.AddCopy(api.AddSubstance("Antidote"));
        var screen = await LoadedScreenAsync(api);
        Select(screen, screen.Substances[0]);
        screen.SelectedCopies.Add(screen.Copies[0]);

        await screen.ReprintCommand.ExecuteAsync();

        Assert.Equal($"{{\"copyIds\":[\"{copy.Id:D}\"]}}", api.Submissions.Single().Body);
    }

    [Fact]
    public async Task ArchivingASubstanceAsksFirst()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        Select(screen, screen.Substances[0]);

        await screen.ToggleArchivedCommand.ExecuteAsync();

        Assert.Equal(("Archive the substance “Antidote”? It can no longer be printed or added to a recipe. Its copies keep working.", true),
            (dialogs.LastConfirmation!.Message, api.Substances[0].IsArchived));
    }

    [Fact]
    public async Task ItalianLabelsAgreeWithSostanza()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidoto", isArchived: true);
        var screen = await LoadedScreenAsync(api, locale: "it");

        screen.ShowArchived = true;

        Assert.Equal(("Nuova sostanza", "Mostra archiviate", "Antidoto (Archiviata) — Cure"),
            (screen.NewLabel, screen.ShowArchivedLabel, screen.Substances.Single().DisplayName));
    }

    [Fact]
    public async Task EnglishLabelsNameTheScreen()
    {
        var screen = await LoadedScreenAsync(new FakeSubstanceApi());

        Assert.Equal(("Substances", "Substance types", "Recipe", "Use mode", "Efficacy"),
            (screen.SubstancesHeading, screen.ManageTypesLabel, screen.RecipeHeading, screen.UseModeLabel, screen.EfficacyLabel));
    }

    private static async Task<SubstanceScreenViewModel> LoadedScreenAsync(FakeSubstanceApi api, FakeSubstanceDialogs? dialogs = null,
        string locale = "en")
    {
        var screen = new SubstanceScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeSubstanceDialogs(),
            "http://localhost:5000/api", locale, FakeSubstanceApi.SubstancesHref);
        await screen.LoadAsync();
        return screen;
    }

    /// <summary>Clicks one row, as the list does: it becomes the shown substance and the only one to print.</summary>
    private static void Select(SubstanceScreenViewModel screen, SubstanceListItem substance)
    {
        screen.SelectedSubstance = substance;
        screen.SelectedSubstances.Add(substance);
    }
}
