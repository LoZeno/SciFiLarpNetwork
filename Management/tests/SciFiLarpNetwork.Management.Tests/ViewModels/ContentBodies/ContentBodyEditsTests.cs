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
    [InlineData("one\n\n![Dock](media:1)\n\ntwo", 0, 26, "**one**\n\n![Dock](media:1)\n\n**two**", "one**\n\n![Dock](media:1)\n\n**two")]
    [InlineData("one\n\n---\n\ntwo", 0, 13, "**one**\n\n---\n\n**two**", "one**\n\n---\n\n**two")]
    [InlineData("one\n```\na - b\n```\ntwo", 0, 21, "**one**\n```\na - b\n```\n**two**", "one**\n```\na - b\n```\n**two")]
    [InlineData("![Dock](media:1)", 0, 16, "![Dock](media:1)", "![Dock](media:1)")]
    public void WrapMarksOnlyTheWordsOfEachLine(string text, int start, int end, string expected, string selected)
    {
        var edit = ContentBodyEdits.Wrap(text, start, end, "**");

        Assert.Equal((expected, selected), (edit.Text, edit.Text[edit.SelectionStart..edit.SelectionEnd]));
    }

    [Theory]
    [InlineData("Owes me 200", 5, 7, "*")]
    [InlineData("Owes me 200", 5, 7, "**")]
    [InlineData("Owes **me** 200", 7, 9, "*")]
    [InlineData("- one\n\n- two", 0, 12, "**")]
    [InlineData("", 0, 0, "**")]
    [InlineData("Vex (**owes**) me", 0, 17, "*")]
    [InlineData("2*50 credits", 0, 12, "*")]
    [InlineData("2*50 credits", 0, 12, "**")]
    [InlineData("**Owes me 200**", 7, 9, "**")]
    [InlineData("**Owes me 200**", 2, 6, "**")]
    [InlineData("**Owes me 200**", 7, 7, "**")]
    [InlineData("**Owes me 200**", 4, 4, "**")]
    [InlineData("**Owes** me", 8, 8, "**")]
    public void WrapPressedTwiceRestoresTheText(string text, int start, int end, string marker)
    {
        var first = ContentBodyEdits.Wrap(text, start, end, marker);

        Assert.Equal(text, ContentBodyEdits.Wrap(first.Text, first.SelectionStart, first.SelectionEnd, marker).Text);
    }

    [Theory]
    [InlineData("call *Zed*", 0, 10, "*", "call Zed")]
    [InlineData("**one** and **two**", 0, 19, "**", "one and two")]
    public void WrapPressedTwiceLeavesNoMarksAmongTheWords(string text, int start, int end, string marker, string expected)
    {
        var first = ContentBodyEdits.Wrap(text, start, end, marker);

        Assert.Equal(expected, ContentBodyEdits.Wrap(first.Text, first.SelectionStart, first.SelectionEnd, marker).Text);
    }

    [Theory]
    [InlineData("**me**", 0, 6, "**", "me")]
    [InlineData("**me**", 2, 4, "*", "***me***")]
    [InlineData("***me***", 3, 5, "*", "**me**")]
    [InlineData("***me***", 0, 8, "**", "*me*")]
    [InlineData("**a *b* c**", 0, 11, "**", "a *b* c")]
    [InlineData("**one**\ntwo", 0, 11, "**", "**one**\n**two**")]
    [InlineData("**one** and **two**", 0, 19, "**", "**one and two**")]
    [InlineData("Vex **owes** me **200**", 6, 21, "**", "Vex **owes me 200**")]
    [InlineData("*one* and *two*", 1, 14, "*", "*one and two*")]
    [InlineData("**Owes me 200**", 7, 9, "**", "**Owes** me **200**")]
    [InlineData("**Owes me 200**", 2, 6, "**", "Owes **me 200**")]
    [InlineData("**Owes me 200**", 10, 13, "**", "**Owes me** 200")]
    [InlineData("***Owes me 200***", 8, 10, "*", "***Owes* me *200***")]
    [InlineData("**Owes me 200**", 7, 9, "*", "**Owes *me* 200**")]
    [InlineData("2 * 3 and 4 * 5", 4, 11, "*", "2 * *3 and 4* * 5")]
    [InlineData("**one**two**three**", 0, 19, "**", "**onetwothree**")]
    [InlineData("**Meet Zed. Pay 200**", 7, 10, "**", "**Meet** Zed. **Pay 200**")]
    [InlineData("**Vex (owes) me**", 7, 11, "**", "**Vex** (owes) **me**")]
    [InlineData("**Dock 4!**", 7, 8, "**", "**Dock** 4!")]
    [InlineData("**Zed ![a](media:1) me**", 2, 5, "**", "Zed **![a](media:1) me**")]
    [InlineData("**Owes** me", 9, 11, "**", "**Owes me**")]
    [InlineData("**Vex *owes* me**", 7, 11, "**", "**Vex** *owes* **me**")]
    [InlineData("*Vex **owes me** 200*", 7, 11, "*", "*Vex* **owes *me*** *200*")]
    [InlineData("Zed *pays* Vex", 0, 10, "*", "*Zed pays* Vex")]
    [InlineData("Vex (**owes**) me", 0, 17, "**", "**Vex (owes) me**")]
    [InlineData("*Zed pay* Vex", 5, 13, "*", "*Zed pay Vex*")]
    [InlineData("**Owes** **me**", 0, 15, "**", "Owes me")]
    [InlineData("***dock. pay* now** 200", 3, 17, "**", "*dock. pay* now 200")]
    public void WrapChangesOnlyItsOwnEmphasis(string text, int start, int end, string marker, string expected) =>
        Assert.Equal(expected, ContentBodyEdits.Wrap(text, start, end, marker).Text);

    [Theory]
    [InlineData("**", "Owes **me**", 9, "Owes **me**|")]
    [InlineData("*", "*me*", 3, "*me*|")]
    [InlineData("**", "Owes **me **", 10, "Owes **me** |")]
    [InlineData("*", "***me***", 5, "***me*|**")]
    [InlineData("**", "***me***", 6, "***me***|")]
    [InlineData("*", "* one *me*", 9, "* one *me*|")]
    [InlineData("*", "**me**", 4, "**me*|***")]
    [InlineData("**", "Owes**me**", 4, "Owes**|me**")]
    [InlineData("**", "**Owes me**", 7, "**Owes** |**me**")]
    [InlineData("**", "**Owes**", 2, "|**Owes**")]
    [InlineData("**", "**Owes** ", 9, "**Owes |**")]
    public void WrapAtACaretEndsOrContinuesTheEmphasis(string marker, string text, int caret, string expected)
    {
        var edit = ContentBodyEdits.Wrap(text, caret, caret, marker);

        Assert.Equal(expected, edit.Text.Insert(edit.SelectionStart, "|"));
    }

    [Theory]
    [InlineData("Debts", 0, 5, "## ")]
    [InlineData("one\n\ntwo", 0, 8, "- ")]
    [InlineData("one\r\ntwo", 0, 8, "- ")]
    [InlineData("  one", 2, 2, "- ")]
    [InlineData("one\ntwo", 0, 7, "1. ")]
    [InlineData("", 0, 0, "1. ")]
    public void PrefixLinesPressedTwiceRestoresTheText(string text, int start, int end, string prefix)
    {
        var first = ContentBodyEdits.PrefixLines(text, start, end, PrefixAt(prefix));

        Assert.Equal(text, ContentBodyEdits.PrefixLines(first.Text, first.SelectionStart, first.SelectionEnd, PrefixAt(prefix)).Text);
    }

    [Theory]
    [InlineData("1. ", "- one\n- two", "1. one\n2. two")]
    [InlineData("- ", "1. one\n2) two", "- one\n- two")]
    [InlineData("- ", "* one\n+ two", "one\ntwo")]
    [InlineData("- ", "- one\ntwo", "- one\n- two")]
    [InlineData("- ", "- ## one\ntwo", "- ## one\n- two")]
    [InlineData("1. ", "- one\n  - two", "1. one\n  2. two")]
    [InlineData("## ", "# Debts", "## Debts")]
    [InlineData("## ", "- Debts", "## Debts")]
    [InlineData("## ", "- ## Debts", "## Debts")]
    [InlineData("- ", "## Debts", "- Debts")]
    [InlineData("1. ", "- 12. Meet Zed\n- 14. Pay Vex", "1. 12. Meet Zed\n2. 14. Pay Vex")]
    [InlineData("- ", "1. 12. Meet Zed\n2. 14. Pay Vex", "- 12. Meet Zed\n- 14. Pay Vex")]
    [InlineData("## ", "- 12. Meet Zed", "## 12. Meet Zed")]
    [InlineData("- ", "one\n- - -\ntwo", "- one\n- - -\n- two")]
    [InlineData("- ", "one\n```\n# a\n```\ntwo", "- one\n```\n# a\n```\n- two")]
    [InlineData("## ", "> Ask Zed", "> ## Ask Zed")]
    [InlineData("## ", "> > Ask Zed", "> > ## Ask Zed")]
    [InlineData("- ", "> Ask Zed", "> - Ask Zed")]
    [InlineData("1. ", "> ## Ask Zed", "> 1. Ask Zed")]
    [InlineData("## ", "> ## Ask Zed", "> Ask Zed")]
    public void PrefixLinesLeavesOneMarkerOnEachLine(string prefix, string text, string expected) =>
        Assert.Equal(expected, ContentBodyEdits.PrefixLines(text, 0, text.Length, PrefixAt(prefix)).Text);

    [Theory]
    [InlineData("- ", 4, 2)]
    [InlineData("- ", 1, 0)]
    [InlineData("1. ", 4, 5)]
    public void PrefixLinesKeepsTheCaretInItsPlaceWhenAMarkerGoes(string prefix, int caret, int expected)
    {
        var edit = ContentBodyEdits.PrefixLines("- Pays", caret, caret, PrefixAt(prefix));

        Assert.Equal((expected, expected), (edit.SelectionStart, edit.SelectionEnd));
    }

    private static Func<int, string> PrefixAt(string first) => number => first == "1. " ? $"{number}. " : first;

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

    [Theory]
    [InlineData("one\ntwo\nthree", 0, 4, "1. one\ntwo\nthree")]
    [InlineData("one\n\ntwo", 0, 8, "1. one\n\n2. two")]
    [InlineData("one\r\n\r\ntwo", 0, 10, "1. one\r\n\r\n2. two")]
    public void PrefixLinesLeavesOutBlankAndUnselectedLines(string text, int start, int end, string expected) =>
        Assert.Equal(expected, ContentBodyEdits.PrefixLines(text, start, end, number => $"{number}. ").Text);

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
