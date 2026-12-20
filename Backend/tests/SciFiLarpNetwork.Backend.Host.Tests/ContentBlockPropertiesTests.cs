using System.Text.Json;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class ContentBlockPropertiesTests
{
    private static readonly Guid MediaId = new("7c1f0f0e-3a52-4d8c-9b1e-2f6a4f0f9a11");

    [Fact]
    public void TextKeepsItsRunsAndEmphasis() =>
        Assert.Equal(
            [new ContentInlineProperties("Call ", false, false, false), new ContentInlineProperties("now", true, false, false)],
            Build("Call **now**").Single().Inlines!);

    [Theory]
    [InlineData("## Dock", "text", 2, "")]
    [InlineData("- Dock", "text", 0, "•")]
    [InlineData("3. Dock", "text", 0, "3.")]
    public void TextTellsItsHeadingLevelAndMarker(string body, string type, int headingLevel, string marker)
    {
        var block = Build(body).Single();

        Assert.Equal((type, headingLevel, marker), (block.Type, block.HeadingLevel, block.Marker));
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<b>bold</b>")]
    public void RawHtmlStaysText(string body) =>
        Assert.Equal(body, string.Concat(Build(body).SelectMany(block => block.Inlines!).Select(run => run.Text)));

    [Fact]
    public void RuleIsItsOwnBlock() => Assert.Equal("rule", Build("---").Single().Type);

    [Fact]
    public void PictureCarriesItsIdentifierAndText()
    {
        var block = Build($"![The dock](media:{MediaId:D})").Single();

        Assert.Equal(("media", MediaId, "picture", "The dock"), (block.Type, block.MediaId, block.MediaKind, block.MediaText));
    }

    [Fact]
    public void VideoCarriesItsOptions() =>
        Assert.Equal(
            ["autoplay", "loop"],
            Build($"![Launch](media:{MediaId:D}?autoplay&loop)", ContentMediaKind.Video).Single().VideoOptions!);

    [Fact]
    public void UnknownMediaIsAProblem() =>
        Assert.Equal("errors.unknownMedia", Build($"![The dock](media:{MediaId:D})", kind: null).Single().ProblemCode);

    [Fact]
    public void ExternalPictureIsAProblem() =>
        Assert.Equal("errors.externalImage", Build("![The dock](https://example.org/dock.png)").Single().ProblemCode);

    [Fact]
    public void AnUnknownBlockIsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentBlockProperties.From([new UnknownBlock()]));

    private static IReadOnlyList<ContentBlockProperties> Build(string body, ContentMediaKind? kind = ContentMediaKind.Picture) =>
        ContentBlockProperties.From(new ContentBlockBuilder(_ => kind).Build(body));

    private sealed record UnknownBlock() : ContentBlock(0);
}
