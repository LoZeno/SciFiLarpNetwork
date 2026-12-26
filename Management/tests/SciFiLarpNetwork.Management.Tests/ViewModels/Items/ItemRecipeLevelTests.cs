using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Items;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Items;

public sealed class ItemRecipeLevelTests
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
    public async Task DetailsHideTheLevelWithoutComponents()
    {
        var api = new FakeItemApi();
        api.AddItem("Blaster");

        var screen = await OpenAsync(api);

        Assert.False(screen.HasRecipeLevel);
    }

    [Theory]
    [InlineData("en", "Recipe level")]
    [InlineData("it", "Livello ricetta")]
    public async Task EditDialogStartsWithTheSavedLevel(string locale, string label)
    {
        var dialogs = new FakeItemDialogs();
        var screen = await OpenAsync(ApiWithRecipe(7), dialogs, locale);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal((true, label, "7"),
            (dialogs.LastEditor!.HasRecipeLevel, dialogs.LastEditor.RecipeLevelLabel, dialogs.LastEditor.RecipeLevelText));
    }

    [Fact]
    public async Task EditDialogHidesTheLevelWithoutComponents()
    {
        var api = new FakeItemApi();
        api.AddItem("Blaster");
        var dialogs = new FakeItemDialogs();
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

        Assert.Equal(12, SentLevel(api, "update-item"));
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

        Assert.Equal(7, SentLevel(api, "create-item"));
    }

    [Fact]
    public async Task RemovingEveryComponentOfACloneResetsItsLevel()
    {
        var api = ApiWithRecipe(7);
        var screen = await OpenAsync(api, Saving(editor =>
        {
            editor.SelectedComponent = editor.Components[0];
            editor.RemoveComponentCommand.Execute(null);
        }));

        await screen.CloneCommand.ExecuteAsync();

        Assert.Equal(0, SentLevel(api, "create-item"));
    }

    private static FakeItemApi ApiWithRecipe(int level)
    {
        var api = new FakeItemApi();
        var product = api.AddItem("Blaster");
        product.RecipeLevel = level;
        product.Components.Add((api.AddItem("Power cell").Id, 2));
        return api;
    }

    private static FakeItemDialogs Saving(Action<ItemEditorViewModel> change) => new()
    {
        OnItemEditor = editor =>
        {
            change(editor);
            return editor.SaveCommand.ExecuteAsync();
        }
    };

    private static async Task<ItemScreenViewModel> OpenAsync(FakeItemApi api, FakeItemDialogs? dialogs = null, string locale = "en")
    {
        var screen = new ItemScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeItemDialogs(),
            "http://localhost:5000/api", locale, FakeItemApi.ItemsHref);
        await screen.LoadAsync();
        screen.SelectedItem = screen.Items.Single(item => item.Name == "Blaster");
        return screen;
    }

    private static int SentLevel(FakeItemApi api, string actionName) =>
        JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == actionName).Body!)
            .RootElement.GetProperty("recipeLevel").GetInt32();
}
