using SciFiLarpNetwork.Management.ViewModels.ContentBodies;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentBodies;

public sealed class ContentBodyEditsTests
{
    [Fact]
    public void WrapPutsTheMarkerAroundTheSelection() =>
        Assert.Equal(new ContentBodyEdit("a **bc** d", 4, 6), ContentBodyEdits.Wrap("a bc d", 2, 4, "**"));

    [Fact]
    public void WrapWithNothingSelectedPutsTheCaretBetweenTheMarkers() =>
        Assert.Equal(new ContentBodyEdit("ab**c", 3, 3), ContentBodyEdits.Wrap("abc", 2, 2, "*"));

    [Fact]
    public void WrapAcceptsASelectionMadeBackwards() =>
        Assert.Equal("a *bc* d", ContentBodyEdits.Wrap("a bc d", 4, 2, "*").Text);

    [Theory]
    [InlineData("Owes me 200", 5, 8, "Owes **me** 200", "me")]
    [InlineData("Owes me 200", 4, 7, "Owes **me** 200", "me")]
    [InlineData("one\n\ntwo", 0, 8, "**one**\n\n**two**", "one**\n\n**two")]
    [InlineData("one\r\ntwo", 0, 8, "**one**\r\n**two**", "one**\r\n**two")]
    [InlineData("- one\n2. two", 0, 12, "- **one**\n2. **two**", "one**\n2. **two")]
    [InlineData("200 - 5", 4, 7, "200 **- 5**", "- 5")]
    [InlineData("a b", 1, 2, "a ****b", "")]
    public void WrapMarksOnlyTheWordsOfEachLine(string text, int start, int end, string expected, string selected)
    {
        var edit = ContentBodyEdits.Wrap(text, start, end, "**");

        Assert.Equal((expected, selected), (edit.Text, edit.Text[edit.SelectionStart..edit.SelectionEnd]));
    }

    [Theory]
    [InlineData("", 0, 2)]
    [InlineData("Owes me\nPays", 12, 14)]
    [InlineData("Pays", 2, 4)]
    public void PrefixLinesKeepsTheCaretInItsPlace(string text, int caret, int expected)
    {
        var edit = ContentBodyEdits.PrefixLines(text, caret, caret, _ => "- ");

        Assert.Equal((expected, expected), (edit.SelectionStart, edit.SelectionEnd));
    }

    [Fact]
    public void PrefixLinesKeepsTheSelectedLinesSelected() =>
        Assert.Equal(new ContentBodyEdit("- one\n- two", 0, 11), ContentBodyEdits.PrefixLines("one\ntwo", 1, 5, _ => "- "));

    [Fact]
    public void PrefixLinesStartsEveryTouchedLine() =>
        Assert.Equal("intro\n- one\n- two\nend", ContentBodyEdits.PrefixLines("intro\none\ntwo\nend", 7, 11, _ => "- ").Text);

    [Fact]
    public void PrefixLinesNumbersTheLines() =>
        Assert.Equal("1. one\n2. two", ContentBodyEdits.PrefixLines("one\ntwo", 0, 7, number => $"{number}. ").Text);

    [Fact]
    public void PrefixLinesWithACaretChangesOnlyItsLine() =>
        Assert.Equal("one\n## two", ContentBodyEdits.PrefixLines("one\ntwo", 5, 5, _ => "## ").Text);

    [Fact]
    public void InsertBlockSeparatesTheBlockFromTheTextAround() =>
        Assert.Equal(new ContentBodyEdit("Before.\n\n![x](media:1)\n\nAfter.", 24, 24), ContentBodyEdits.InsertBlock("Before. After.", 8, 8, "![x](media:1)"));

    [Fact]
    public void InsertBlockIntoAnEmptyBodyAddsOnlyTheBlock() =>
        Assert.Equal("![x](media:1)", ContentBodyEdits.InsertBlock(string.Empty, 0, 0, "![x](media:1)").Text);

    [Fact]
    public void InsertBlockReplacesTheSelection() =>
        Assert.Equal("A\n\n![x](media:1)\n\nC", ContentBodyEdits.InsertBlock("A\n\nB\n\nC", 3, 4, "![x](media:1)").Text);
}
