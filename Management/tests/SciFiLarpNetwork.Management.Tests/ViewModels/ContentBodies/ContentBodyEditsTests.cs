using System.Text.Json;
using System.Text.Json.Serialization;
using Jint.Runtime;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentBodies;

public sealed class ContentBodyEditsTests
{
    private static readonly JsonSerializerOptions CaseJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly Lazy<IReadOnlyDictionary<string, ToolbarCase>> SharedCases = new(LoadSharedCases);

    /// <summary>The toolbar library's own cases (SPEC-57), here run through the bundled file and Jint.</summary>
    public static TheoryData<string> SharedCaseNames => [.. SharedCases.Value.Keys];

    [Theory]
    [MemberData(nameof(SharedCaseNames))]
    public void PressGivesTheResultOfTheSharedCase(string name)
    {
        var toolbarCase = SharedCases.Value[name];

        Assert.Equal(toolbarCase.Expected, toolbarCase.Run());
    }

    [Fact]
    public void PressInATextThatNeedsTooMuchStackFails() =>
        Assert.Throws<JavaScriptException>(PressInATextThatNeedsTooMuchStack);

    [Fact]
    public void PressWorksAfterAPressThatFailed()
    {
        Record.Exception(PressInATextThatNeedsTooMuchStack);

        Assert.Equal(new ContentBodyEdit("a **word**", 4, 8), ContentBodyEdits.Press(ToolbarButton.Bold, "a word", 2, 6));
    }

    [Fact]
    public void InsertBlockSeparatesTheBlockFromTheTextAround() =>
        Assert.Equal(new ContentBodyEdit("Before.\n\n![x](media:1)\n\nAfter.", 24, 24), ContentBodyEdits.InsertBlock("Before. After.", 8, 8, "![x](media:1)"));

    [Fact]
    public void InsertBlockIntoAnEmptyBodyAddsOnlyTheBlock() =>
        Assert.Equal("![x](media:1)", ContentBodyEdits.InsertBlock(string.Empty, 0, 0, "![x](media:1)").Text);

    [Fact]
    public void InsertBlockReplacesTheSelection() =>
        Assert.Equal("A\n\n![x](media:1)\n\nC", ContentBodyEdits.InsertBlock("A\n\nB\n\nC", 3, 4, "![x](media:1)").Text);

    /// <summary>Without a limit in the engine, this ends the whole process instead of throwing.</summary>
    private static void PressInATextThatNeedsTooMuchStack() =>
        ContentBodyEdits.Press(ToolbarButton.Bold, "a " + new string('*', 1500), 750, 750);

    private static Dictionary<string, ToolbarCase> LoadSharedCases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "markdown-actions-cases.json");
        var cases = JsonSerializer.Deserialize<ToolbarCase[]>(File.ReadAllText(path), CaseJsonOptions)
            ?? throw new InvalidOperationException($"{path} holds no cases.");
        return cases.ToDictionary(toolbarCase => toolbarCase.Name);
    }

    private sealed record ToolbarCase(string Name, ToolbarButton Button, string Text, int Start, int End, int? Presses, ExpectedEdit Expected)
    {
        public ExpectedEdit Run()
        {
            var edit = new ContentBodyEdit(Text, Start, End);
            for (var count = 0; count < (Presses ?? 1); count++)
            {
                edit = ContentBodyEdits.Press(Button, edit.Text, edit.SelectionStart, edit.SelectionEnd);
            }

            return Expected.Start is null
                ? new ExpectedEdit(edit.Text, null, null)
                : new ExpectedEdit(edit.Text, edit.SelectionStart, edit.SelectionEnd);
        }
    }

    private sealed record ExpectedEdit(string Text, int? Start, int? End);
}
