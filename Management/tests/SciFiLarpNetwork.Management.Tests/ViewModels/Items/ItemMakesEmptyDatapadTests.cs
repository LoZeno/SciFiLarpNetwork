using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Items;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Items;

/// <summary>The mark of an item whose workbench products are empty datapads (SPEC-72).</summary>
public sealed class ItemMakesEmptyDatapadTests
{
    [Theory]
    [InlineData("en", "Makes an empty datapad")]
    [InlineData("it", "Crea un datapad vuoto")]
    public async Task DetailsShowTheMark(string locale, string label)
    {
        var screen = await OpenAsync(ApiWithRecipe(isMarked: true), locale: locale);

        Assert.Equal((true, label), (screen.DetailMakesEmptyDatapad, screen.MakesEmptyDatapadLabel));
    }

    [Fact]
    public async Task DetailsOfAnUnmarkedItemDoNotShowTheMark()
    {
        var screen = await OpenAsync(ApiWithRecipe(isMarked: false));

        Assert.False(screen.DetailMakesEmptyDatapad);
    }

    [Theory]
    [InlineData("en", "Makes an empty datapad",
        "When a player makes this item at the workbench, a new empty datapad is created and its card is printed.")]
    [InlineData("it", "Crea un datapad vuoto",
        "Quando un giocatore crea questo oggetto al banco, viene creato un nuovo datapad vuoto e ne viene stampato il cartellino.")]
    public async Task DialogExplainsTheMark(string locale, string label, string help)
    {
        var dialogs = new FakeItemDialogs();
        var screen = await OpenAsync(ApiWithRecipe(isMarked: false), dialogs, locale);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal((label, help), (dialogs.LastEditor!.MakesEmptyDatapadLabel, dialogs.LastEditor.MakesEmptyDatapadHelp));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EditDialogStartsWithTheSavedMark(bool isMarked)
    {
        var dialogs = new FakeItemDialogs();
        var screen = await OpenAsync(ApiWithRecipe(isMarked), dialogs);

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(isMarked, dialogs.LastEditor!.MakesEmptyDatapad);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangedMarkIsSent(bool isMarked)
    {
        var api = ApiWithRecipe(!isMarked);
        var screen = await OpenAsync(api, Saving(editor => editor.MakesEmptyDatapad = isMarked));

        await screen.EditCommand.ExecuteAsync();

        Assert.Equal(isMarked, SentMark(api, "update-item"));
    }

    [Fact]
    public async Task CloneCopiesTheMark()
    {
        var api = ApiWithRecipe(isMarked: true);
        var screen = await OpenAsync(api, Saving(editor => editor.Name = "Copy"));

        await screen.CloneCommand.ExecuteAsync();

        Assert.True(SentMark(api, "create-item"));
    }

    [Fact]
    public async Task RemovingEveryComponentOfACloneRemovesTheMark()
    {
        var dialogs = Saving(editor =>
        {
            editor.SelectedComponent = editor.Components[0];
            editor.RemoveComponentCommand.Execute(null);
        });
        var screen = await OpenAsync(ApiWithRecipe(isMarked: true), dialogs);

        await screen.CloneCommand.ExecuteAsync();

        Assert.False(dialogs.LastEditor!.MakesEmptyDatapad);
    }

    private static FakeItemApi ApiWithRecipe(bool isMarked)
    {
        var api = new FakeItemApi();
        var product = api.AddItem("Tablet");
        product.MakesEmptyDatapad = isMarked;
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
        screen.SelectedItem = screen.Items.Single(item => item.Name == "Tablet");
        return screen;
    }

    private static bool SentMark(FakeItemApi api, string actionName) =>
        JsonDocument.Parse(api.Submissions.Single(submission => submission.ActionName == actionName).Body!)
            .RootElement.GetProperty("makesEmptyDatapad").GetBoolean();
}
