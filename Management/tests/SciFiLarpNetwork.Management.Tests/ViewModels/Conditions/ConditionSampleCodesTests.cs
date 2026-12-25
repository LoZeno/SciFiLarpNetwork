using System.Text.Json;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Conditions;

/// <summary>The sample codes in the Condition catalog and its editor (WEBFORM-06).</summary>
public sealed class ConditionSampleCodesTests
{
    [Fact]
    public async Task EditorShowsTheCodesOfTheCondition()
    {
        var editor = await EditFeverAsync(_ => Task.CompletedTask);

        Assert.Equal(["AB1", "XK42"], CodesOf(editor));
    }

    [Fact]
    public async Task AddedCodeIsUpperCaseAndInOrderAndTheBoxIsEmptied()
    {
        var editor = await EditFeverAsync(editor =>
        {
            Add(editor, " mm7 ");
            return Task.CompletedTask;
        });

        Assert.Equal(("AB1,MM7,XK42", ""), (string.Join(",", CodesOf(editor)), editor.NewSampleCode));
    }

    [Fact]
    public async Task CodeTheConditionAlreadyHasIsNotAddedTwice()
    {
        var editor = await EditFeverAsync(editor =>
        {
            Add(editor, "xk42");
            return Task.CompletedTask;
        });

        Assert.Equal(["AB1", "XK42"], CodesOf(editor));
    }

    [Fact]
    public async Task SavingSendsTheAddedAndKeptCodesWithoutTheRemovedOne()
    {
        var api = new FakeConditionApi();
        await EditFeverAsync(async editor =>
        {
            editor.SampleCodes.Single(row => row.Code == "AB1").RemoveCommand.Execute(null);
            Add(editor, "MM7");
            await editor.SaveCommand.ExecuteAsync();
        }, api);

        Assert.Equal(["MM7", "XK42"], SentCodes(api));
    }

    [Fact]
    public async Task CodeTypedButNotAddedIsSavedToo()
    {
        var api = new FakeConditionApi();
        await EditFeverAsync(async editor =>
        {
            editor.NewSampleCode = "MM7";
            await editor.SaveCommand.ExecuteAsync();
        }, api);

        Assert.Equal(["AB1", "MM7", "XK42"], SentCodes(api));
    }

    [Theory]
    [InlineData("en", "Use 3 to 16 letters and digits for a sample code.")]
    [InlineData("it", "Usa da 3 a 16 lettere e cifre per il codice campione.")]
    public async Task MalformedCodeIsRefusedWithoutSaving(string locale, string message)
    {
        var api = new FakeConditionApi();
        var editor = await EditFeverAsync(async editor =>
        {
            editor.NewSampleCode = "X-1";
            await editor.SaveCommand.ExecuteAsync();
        }, api, locale);

        Assert.Equal((message, "X-1", 0), (editor.ErrorMessage, editor.NewSampleCode, api.Submissions.Count));
    }

    [Theory]
    [InlineData("en", "The condition Rash already has the code RR9.")]
    [InlineData("it", "La condizione Rash ha già il codice RR9.")]
    public async Task CodeOfAnotherConditionIsRefusedNamingBoth(string locale, string message)
    {
        var api = new FakeConditionApi();
        api.AddCondition("Rash", isArchived: true).SampleCodes = ["RR9"];
        var editor = await EditFeverAsync(async editor =>
        {
            Add(editor, "MM7");
            Add(editor, "rr9");
            await editor.SaveCommand.ExecuteAsync();
        }, api, locale);

        Assert.Equal((message, false), (editor.ErrorMessage, editor.IsSaved));
    }

    [Fact]
    public async Task StaleSaveShowsTheLatestCodes()
    {
        var api = new FakeConditionApi();
        var editor = await EditFeverAsync(async editor =>
        {
            var fever = api.ConditionList.Single();
            fever.SampleCodes = ["ZZ9"];
            fever.Version++;
            await editor.SaveCommand.ExecuteAsync();
        }, api);

        Assert.Equal(["ZZ9"], CodesOf(editor));
    }

    [Fact]
    public async Task RemoveButtonNamesItsCodeForScreenReaders()
    {
        var editor = await EditFeverAsync(_ => Task.CompletedTask);

        Assert.Equal("Remove sample code AB1", editor.SampleCodes[0].RemoveName);
    }

    [Fact]
    public async Task ReaderSeesTheCodesOfTheSelectedCondition()
    {
        var api = new FakeConditionApi { CanWrite = false };
        api.AddCondition("Fever").SampleCodes = ["AB1", "XK42"];

        var catalog = await LoadedCatalogAsync(api, new FakeConditionDialogs());
        catalog.SelectedEntry = catalog.Entries[0];

        Assert.Equal(("AB1, XK42", false), (catalog.SelectedSampleCodes, catalog.EditCommand.CanExecute(null)));
    }

    /// <summary>Edits the condition Fever, which has the codes AB1 and XK42, and returns the dialog as it was left.</summary>
    private static async Task<ConditionEditorViewModel> EditFeverAsync(
        Func<ConditionEditorViewModel, Task> act, FakeConditionApi? api = null, string locale = "en")
    {
        api ??= new FakeConditionApi();
        api.AddCondition("Fever", "Feels weak").SampleCodes = ["AB1", "XK42"];
        var dialogs = new FakeConditionDialogs { OnEditor = act };
        var catalog = await LoadedCatalogAsync(api, dialogs, locale);
        catalog.SelectedEntry = catalog.Entries.Single(entry => entry.Name == "Fever");
        await catalog.EditCommand.ExecuteAsync();
        return dialogs.LastEditor!;
    }

    private static async Task<ConditionCatalogViewModel> LoadedCatalogAsync(
        FakeConditionApi api, FakeConditionDialogs dialogs, string locale = "en")
    {
        var screen = await ConditionScreenViewModelTests.LoadedScreenAsync(api, dialogs, locale);
        await screen.CatalogCommand.ExecuteAsync();
        return dialogs.LastCatalog!;
    }

    private static void Add(ConditionEditorViewModel editor, string code)
    {
        editor.NewSampleCode = code;
        editor.AddSampleCodeCommand.Execute(null);
    }

    private static string[] CodesOf(ConditionEditorViewModel editor) => [.. editor.SampleCodes.Select(row => row.Code)];

    private static string?[] SentCodes(FakeConditionApi api) =>
    [
        .. JsonDocument.Parse(api.Submissions.Single().Body!).RootElement.GetProperty("sampleCodes").EnumerateArray()
            .Select(code => code.GetString())
    ];
}
