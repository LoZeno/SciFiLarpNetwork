using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Tests.Infrastructure.ContentMarkdown;

public sealed class ContentBodyMediaTests
{
    private const string Harbour = "6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01";
    private const string Launch = "8a2e4b10-7c55-4e0f-8f0e-2d4a7b9c1e02";

    private static readonly Guid HarbourId = Guid.Parse(Harbour);
    private static readonly Guid LaunchId = Guid.Parse(Launch);

    [Fact]
    public void BodyWithoutImagesHasNoEmbeds() =>
        Assert.Empty(ContentBodyMedia.Scan("# Fleet\n\n**Tonight** at the dock.\n\n- one\n- two").Embeds);

    [Fact]
    public void BodyWithoutImagesReportsNoProblem() =>
        Assert.Null(ContentBodyMedia.Scan("# Fleet\n\n**Tonight** at the dock.").Problem);

    [Fact]
    public void EmbedsAreFoundInDocumentOrderWithTheirTextAndOptions() =>
        Assert.Equal(
            [
                new ContentMediaEmbed(HarbourId, "Harbour at dawn", ContentVideoOptions.None),
                new ContentMediaEmbed(LaunchId, "Launch", ContentVideoOptions.Autoplay | ContentVideoOptions.Loop | ContentVideoOptions.Controls)
            ],
            ContentBodyMedia.Scan($"Intro\n\n![Harbour at dawn](media:{Harbour})\n\n- ![Launch](media:{Launch}?loop&controls&autoplay)").Embeds);

    [Fact]
    public void FormattedTextIsReadAsPlainText() =>
        Assert.Equal("The big harbour", ContentBodyMedia.Scan($"![The *big* harbour](media:{Harbour})").Embeds.Single().Text);

    [Fact]
    public void ReferenceStyleImagesAreChecked() =>
        Assert.Equal(
            ContentBodyMediaProblem.ExternalImage,
            ContentBodyMedia.Scan("![Harbour][pic]\n\n[pic]: http://example.com/harbour.png").Problem);

    [Theory]
    [InlineData("![Harbour](http://example.com/harbour.png)")]
    [InlineData("![Harbour](/api/v1/news-media/x/content)")]
    [InlineData("![Harbour](data:image/png;base64,AAAA)")]
    [InlineData("![Harbour](MEDIA:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01)")]
    [InlineData("![Harbour]()")]
    public void ImagesOutsideTheLibraryAreRefused(string body) =>
        Assert.Equal(ContentBodyMediaProblem.ExternalImage, ContentBodyMedia.Scan(body).Problem);

    [Theory]
    [InlineData("![Harbour](media:not-a-guid)")]
    [InlineData("![Harbour](media:00000000-0000-0000-0000-000000000000)")]
    [InlineData("![Harbour](media:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01?mute)")]
    [InlineData("![Harbour](media:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01?loop&loop)")]
    [InlineData("![Harbour](media:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01?)")]
    [InlineData("![Harbour](media:6f1c2d6e1b3a4a519d213c1f6a6f0b01)")]
    public void MalformedLibraryAddressesAreRefused(string body) =>
        Assert.Equal(ContentBodyMediaProblem.InvalidReference, ContentBodyMedia.Scan(body).Problem);

    [Theory]
    [InlineData("![](media:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01)")]
    [InlineData("![  ](media:6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01)")]
    public void MediaWithoutTextIsRefused(string body) =>
        Assert.Equal(ContentBodyMediaProblem.MissingText, ContentBodyMedia.Scan(body).Problem);

    [Fact]
    public void RawHtmlImagesAndVideosAreTextSoNoProblem() =>
        Assert.Null(ContentBodyMedia.Scan("<img src=\"http://example.com/x.png\"> <video src=\"x.mp4\" autoplay></video>").Problem);

    [Fact]
    public void RawHtmlImagesAreNotEmbeds() =>
        Assert.Empty(ContentBodyMedia.Scan("<img src=\"http://example.com/x.png\">").Embeds);

    [Fact]
    public void ImagesInsideCodeAreText() =>
        Assert.Null(ContentBodyMedia.Scan("`![Harbour](http://example.com/x.png)`").Problem);

    [Fact]
    public void WrittenEmbedReadsBackTheSame()
    {
        var embed = new ContentMediaEmbed(LaunchId, "Launch [day] *one*", ContentVideoOptions.Autoplay | ContentVideoOptions.Controls);

        Assert.Equal([embed], ContentBodyMedia.Scan(ContentBodyMedia.Write(embed)).Embeds);
    }

    [Theory]
    [InlineData("Intro\n\n![Harbour at dawn](media:{0})\n\nEnd", "Intro\n\nHarbour at dawn\n\nEnd")]
    [InlineData("See ![one](media:{0}) and ![two](media:{0}?loop).", "See one and two.")]
    [InlineData("- **Map** ![A \\[secret\\] *map*](media:{0})", "- **Map** A \\[secret\\] map")]
    [InlineData("![1. Harbour](media:{0})", "1\\. Harbour")]
    [InlineData("![# Harbour](media:{0})", "\\# Harbour")]
    [InlineData("![Harbour][pic]\n\n[pic]: media:{0}", "Harbour\n\n[pic]: media:{0}")]
    [InlineData("[![Harbour](media:{0})](https://example.com)", "[Harbour](https://example.com)")]
    [InlineData("`![Harbour](media:{0})`", "`![Harbour](media:{0})`")]
    public void ReplacedMediaLeaveTheirText(string body, string expected) =>
        Assert.Equal(expected.Replace("{0}", Harbour, StringComparison.Ordinal),
            ContentBodyMedia.ReplaceWithText(body.Replace("{0}", Harbour, StringComparison.Ordinal), _ => true));

    [Fact]
    public void OnlyThePickedMediaAreReplaced() =>
        Assert.Equal($"Harbour ![Launch](media:{Launch})", ContentBodyMedia.ReplaceWithText(
            $"![Harbour](media:{Harbour}) ![Launch](media:{Launch})", mediaId => mediaId == HarbourId));

    [Fact]
    public void LabelledLineAboveAReplacedPictureStaysText() =>
        Assert.Empty(ContentBodyMedia.Scan(ContentBodyMedia.ReplaceWithText(
            $"[Note]: keep this\n\n![Harbour](media:{Harbour})", _ => true)).Embeds);

    [Fact]
    public void PictureInTheTextOfAReplacedOneIsPartOfThatText() =>
        Assert.Equal("Harbour and boat", ContentBodyMedia.ReplaceWithText(
            $"![Harbour and ![boat](media:{Launch})](media:{Harbour})", _ => true));

    [Fact]
    public void WrittenPictureHasNoOptions() =>
        Assert.Equal($"![Harbour](media:{Harbour})", ContentBodyMedia.Write(new ContentMediaEmbed(HarbourId, "Harbour", ContentVideoOptions.None)));
}
