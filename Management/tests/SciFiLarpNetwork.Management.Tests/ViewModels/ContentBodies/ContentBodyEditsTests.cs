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
