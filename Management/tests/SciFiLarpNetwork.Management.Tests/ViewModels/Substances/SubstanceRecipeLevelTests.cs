using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Substances;

public sealed class SubstanceRecipeLevelTests
{
    [Theory]
    [InlineData("en", "Recipe level")]
    [InlineData("it", "Livello ricetta")]
    public async Task DetailsShowTheLevelOfARecipe(string locale, string label)
    {
        var screen = await OpenAsync(ApiWithRecipe(7), locale: locale);

        Assert.Equal((true, label, "7"), (screen.HasRecipeLevel, screen.RecipeLevelLabel, screen.DetailRecipeLevel));
    }

    [Fact]
    public async Task DetailsHideTheLevelWithoutARecipe()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");

        var screen = await OpenAsync(api);

        Assert.False(screen.HasRecipeLevel);
    }

    [Theory]
    [InlineData("en", "Recipe level")]
    [InlineData("it", "Livello ricetta")]
    public async Task EditDialogStartsWithTheSavedLevel(string locale, string label)
    {
        var dialogs = new FakeSubstanceDialogs();
        var screen = await OpenAsync(ApiWithRecipe(7), dialogs, locale);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal((true, label, "7"),
            (dialogs.LastEditor!.HasRecipeLevel, dialogs.LastEditor.RecipeLevelLabel, dialogs.LastEditor.RecipeLevelText));
    }

    [Fact]
    public async Task EditDialogHidesTheLevelWithoutARecipe()
    {
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var dialogs = new FakeSubstanceDialogs();
        var screen = await OpenAsync(api, dialogs);

        await screen.EditCommand.ExecuteAsync();

        Assert.False(dialogs.LastEditor!.HasRecipeLevel);
    }

    [Fact]
    public async Task ChangedLevelIsSent()
    {
        var api = ApiWithRecipe(7);
        var screen = await OpenAsync(api, Saving(editor => editor.RecipeLevelText = " 12 "));

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(12, SentLevel(api, "update-substance"));
    }

    [Theory]
    [InlineData("en", "Use a whole number from 0 to 99 for the recipe level.")]
    [InlineData("it", "Usa un numero intero da 0 a 99 per il livello ricetta.")]
    public async Task LevelThatIsNoNumberIsRefusedInTheDialog(string locale, string expected)
    {
        var api = ApiWithRecipe(7);
        var dialogs = Saving(editor => editor.RecipeLevelText = "two");
        var screen = await OpenAsync(api, dialogs, locale);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal((expected, 0), (dialogs.LastEditor!.ErrorMessage, api.Submissions.Count));
    }

    [Fact]
    public async Task CloneCopiesTheLevel()
    {
        var api = ApiWithRecipe(7);
        var screen = await OpenAsync(api, Saving(editor => editor.Name = "Copy"));

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal(7, SentLevel(api, "create-substance"));
    }

    [Fact]
    public async Task EmptyingTheRecipeOfACloneResetsItsLevel()
    {
        var api = ApiWithRecipe(7);
        var screen = await OpenAsync(api, Saving(editor =>
        {
            editor.SelectedIngredient = editor.Ingredients[0];
            editor.RemoveIngredientCommand.Execute(null);
        }));

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal(0, SentLevel(api, "create-substance"));
    }

    private static FakeSubstanceApi ApiWithRecipe(int level)
    {
        var api = new FakeSubstanceApi();
        var product = api.AddSubstance("Antidote");
        product.RecipeLevel = level;
        product.Ingredients.Add((api.AddIngredient("Salt").Id, 2));
        return api;
    }

    private static FakeSubstanceDialogs Saving(Action<SubstanceEditorViewModel> change) => new()
    {
        OnSubstanceEditor = editor =>
        {
            change(editor);
            return editor.SaveCommand.ExecuteAsync();
        }
    };

    private static async Task<SubstanceScreenViewModel> OpenAsync(
        FakeSubstanceApi api, FakeSubstanceDialogs? dialogs = null, string locale = "en")
    {
        var screen = new SubstanceScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeSubstanceDialogs(),
            "http://localhost:5000/api", locale, FakeSubstanceApi.SubstancesHref);
        await screen.LoadAsync();
        screen.SelectedSubstance = screen.Substances.Single(substance => substance.Name == "Antidote");
        return screen;
    }

    private static int SentLevel(FakeSubstanceApi api, string actionName) =>
        JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == actionName).Body!)
            .RootElement.GetProperty("recipeLevel").GetInt32();
}
