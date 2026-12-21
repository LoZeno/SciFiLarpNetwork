using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Tests.Infrastructure.ContentMarkdown;

public sealed class ContentBlockBuilderTests
{
    private static readonly Guid PictureId = new("6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01");
    private static readonly Guid VideoId = new("8a2e4b10-7c55-4e0f-8f0e-2d4a7b9c1e02");

    private static readonly ContentBlockBuilder Builder = new(
        id => id == PictureId ? ContentMediaKind.Picture : id == VideoId ? ContentMediaKind.Video : null);

    [Fact]
    public void HeadingsKeepTheirLevel() =>
        Assert.Equal([1, 3], Builder.Build("# One\n\n### Three").OfType<ContentTextBlock>().Select(text => text.HeadingLevel));

    [Fact]
    public void EmphasisIsKeptOnTheRuns() =>
        Assert.Equal(
            [new ContentInline("plain "), new ContentInline("bold", IsBold: true), new ContentInline(" "), new ContentInline("italic", IsItalic: true), new ContentInline(" "), new ContentInline("code", IsCode: true)],
            ((ContentTextBlock)Builder.Build("plain **bold** *italic* `code`").Single()).Inlines);

    /// <summary>
    /// A parser update that fails this changes the text of saved contacts, so the contact list projection needs a rebuild.
    /// </summary>
    [Theory]
    [InlineData("a*-b*c", "a*-b*c")]
    [InlineData("price**-5**x", "price**-5**x")]
    [InlineData("\\``x`", "`x")]
    public void MarksBesidePunctuationAreReadAsCommonMarkSays(string body, string expected) =>
        Assert.Equal(expected, ((ContentTextBlock)Builder.Build(body).Single()).PlainText);

    [Fact]
    public void ListItemsGetTheirMarkersAndIndent() =>
        Assert.Equal(
            [("•", 1, "one"), ("•", 1, "two"), ("3.", 1, "three"), ("4.", 1, "four")],
            Builder.Build("- one\n- two\n\n3. three\n4. four").OfType<ContentTextBlock>().Select(text => (text.Marker, text.Indent, text.PlainText)));

    [Theory]
    [InlineData("12. 5. Meet Zed", "1 12. |2 5. Meet Zed")]
    [InlineData("1. > Ask Zed\n2. Call Vex", "1 1. |2  Ask Zed|1 2. Call Vex")]
    [InlineData("1.\n2. b", "1 1. |1 2. b")]
    [InlineData("1. - a\n   - b", "1 1. |2 • a|2 • b")]
    [InlineData("1. ---\n2. b", "1 1. |1 2. b")]
    [InlineData("1. ![Gone](media:none)\n2. b", "1 1. |1 2. b")]
    public void ListItemKeepsItsNumberWhateverItStartsWith(string body, string expected) =>
        Assert.Equal(
            expected,
            string.Join('|', Builder.Build(body).OfType<ContentTextBlock>().Select(text => $"{text.Indent} {text.Marker} {text.PlainText}")));

    [Fact]
    public void QuotesAreIndented() =>
        Assert.Equal(1, Builder.Build("> quoted").Single().Indent);

    [Fact]
    public void RawHtmlStaysText() =>
        Assert.Equal("<script>alert(1)</script>", ((ContentTextBlock)Builder.Build("<script>alert(1)</script>").Single()).PlainText);

    [Fact]
    public void LinksStayText() =>
        Assert.Equal("see the dock", ((ContentTextBlock)Builder.Build("see [the dock](http://example.com)").Single()).PlainText);

    [Theory]
    [InlineData("[Boss]: Zed", "[Boss]: Zed")]
    [InlineData("Ask [Boss] first.\n\n[Boss]: Zed", "Ask [Boss] first.|[Boss]: Zed")]
    [InlineData("[One]: 1\n\nBetween\n\n[Two]: 2", "[One]: 1|Between|[Two]: 2")]
    [InlineData("[One]: 1\r\n\r\nBetween\r\n\r\n[Two]: 2", "[One]: 1|Between|[Two]: 2")]
    [InlineData("- [One]: 1\n- two", "[One]: 1|two")]
    [InlineData("> [One]: 1", "[One]: 1")]
    public void LabelledLinesStayTextInTheirPlace(string body, string expected) =>
        Assert.Equal(expected, string.Join('|', Builder.Build(body).OfType<ContentTextBlock>().Select(text => text.PlainText)));

    [Fact]
    public void LabelledLineUncoveredByTheOneAboveItIsKept() =>
        Assert.Equal(
            ["text:[Boss]: Zed", "text:[Last]: Zed"],
            Builder.Build("[Boss]: Zed\n- \n[Last]: Zed").Select(Describe));

    [Theory]
    [InlineData("[draft")]
    [InlineData("![x")]
    [InlineData("Dock 4 [level 2, [left")]
    [InlineData("**[bold**", "[bold")]
    public void UnclosedBracketIsKept(string body, string? expected = null) =>
        Assert.Equal(expected ?? body, ((ContentTextBlock)Builder.Build(body).Single()).PlainText);

    [Fact]
    public void PictureAfterAnUnclosedBracketIsShown() =>
        Assert.Equal(
            ["text:[see", "picture:Harbour"],
            Builder.Build($"[see ![Harbour](media:{PictureId:D})").Select(Describe));

    [Theory]
    [InlineData("[Boss]: Zed\n[pic]: media:{0}\n\n![Harbour][pic]")]
    [InlineData("> [Boss]: Zed\n> [pic]: media:{0}\n\n![Harbour][pic]")]
    [InlineData("- [Boss]: Zed\n  [pic]: media:{0}\n\n![Harbour][pic]")]
    [InlineData("[Boss]: Zed\n[pic]: media:{0}\n\n![Harbour][pic]\n\n```\nopen")]
    public void LabelledLineAboveAPictureReferenceKeepsBoth(string body) =>
        Assert.Equal(
            ["text:[Boss]: Zed", "picture:Harbour"],
            Builder.Build(body.Replace("{0}", PictureId.ToString("D"), StringComparison.Ordinal)).Select(Describe).Take(2));

    [Fact]
    public void LabelledLineAboveALinkReferenceKeepsBoth() =>
        Assert.Equal(
            ["text:[old]: http://a", "text:see the dock"],
            Builder.Build("[old]: http://a\n[d]: http://b\n\nsee [the dock][d]").Select(Describe));

    [Fact]
    public void AddressOfAReferenceLinkStaysHidden() =>
        Assert.Equal("see the dock", ((ContentTextBlock)Builder.Build("see [the dock][d]\n\n[d]: http://example.com").Single()).PlainText);

    [Fact]
    public void PictureNamedByReferenceIsShown() =>
        Assert.Equal(
            new ContentMediaBlock(PictureId, ContentMediaKind.Picture, "Harbour", ContentVideoOptions.None, 0),
            Builder.Build($"![Harbour][pic]\n\n[pic]: media:{PictureId:D}").Single());

    [Theory]
    [InlineData(">")]
    [InlineData("- ")]
    public void TooDeeplyNestedTextIsShownAsTyped(string marker)
    {
        var body = string.Concat(Enumerable.Repeat(marker, 200)) + "deep";

        Assert.Equal($"{body}\nnext", ((ContentTextBlock)Builder.Build($"{body}\nnext").Single()).PlainText);
    }

    [Fact]
    public void PictureBecomesABlockOfItsOwn() =>
        Assert.Equal(
            ["text:Before", "picture:Harbour at dawn", "text:after"],
            Builder.Build($"Before ![Harbour at dawn](media:{PictureId:D}) after").Select(Describe));

    [Theory]
    [InlineData("**![Harbour](media:{0})**", "picture:Harbour")]
    [InlineData("*Before ![Harbour](media:{0}) after*", "text:Before|picture:Harbour|text:after")]
    [InlineData("[![Harbour](media:{0})](http://a)", "picture:Harbour")]
    public void PictureInsideOtherFormattingIsShown(string body, string expected) =>
        Assert.Equal(
            expected,
            string.Join('|', Builder.Build(body.Replace("{0}", PictureId.ToString("D"), StringComparison.Ordinal)).Select(Describe)));

    [Fact]
    public void ThematicBreakIsARule() =>
        Assert.IsType<ContentRuleBlock>(Builder.Build("---").Single());

    [Fact]
    public void CodeBlockKeepsItsLines() =>
        Assert.Equal("line one\nline two", ((ContentTextBlock)Builder.Build("```\nline one\nline two\n```").Single()).PlainText);

    [Theory]
    [InlineData("```Owes me 200\nPays Friday", "Owes me 200\nPays Friday")]
    [InlineData("```Owes me 200", "Owes me 200")]
    [InlineData("~~~Zed\nPays Friday\n~~~", "Zed\nPays Friday")]
    public void TextOnTheLineThatOpensACodeBlockIsKept(string body, string expected) =>
        Assert.Equal(expected, ((ContentTextBlock)Builder.Build(body).Single()).PlainText);

    [Fact]
    public void PictureCarriesItsIdKindAndText() =>
        Assert.Equal(
            new ContentMediaBlock(PictureId, ContentMediaKind.Picture, "Harbour", ContentVideoOptions.None, 0),
            Builder.Build($"![Harbour](media:{PictureId:D})").Single());

    [Fact]
    public void VideoCarriesItsOptions() =>
        Assert.Equal(
            new ContentMediaBlock(VideoId, ContentMediaKind.Video, "Launch", ContentVideoOptions.Loop | ContentVideoOptions.Autoplay, 0),
            Builder.Build($"![Launch](media:{VideoId:D}?loop&autoplay)").Single());

    [Fact]
    public void ImageFromOutsideTheLibraryIsAProblem() =>
        Assert.Equal(
            new ContentProblemBlock(ContentBlockProblem.ExternalImage, 0),
            Builder.Build("![Logo](http://example.com/logo.png)").Single());

    [Fact]
    public void MediaNotInTheLibraryIsAProblem() =>
        Assert.Equal(
            new ContentProblemBlock(ContentBlockProblem.UnknownMedia, 0),
            Builder.Build($"![Gone](media:{Guid.NewGuid():D})").Single());

    private static string Describe(ContentBlock block) => block switch
    {
        ContentTextBlock text => $"text:{text.PlainText.Trim()}",
        ContentMediaBlock media => $"picture:{media.Text}",
        _ => block.GetType().Name
    };
}
