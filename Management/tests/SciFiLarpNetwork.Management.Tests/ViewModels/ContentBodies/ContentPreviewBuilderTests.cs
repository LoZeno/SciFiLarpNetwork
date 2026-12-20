using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentBodies;

public sealed class ContentPreviewBuilderTests
{
    private static readonly Guid PictureId = new("6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01");
    private static readonly Guid VideoId = new("8a2e4b10-7c55-4e0f-8f0e-2d4a7b9c1e02");
    private static readonly byte[] Picture = [1, 2, 3];

    private static readonly ContentPreviewBuilder Builder = new(
        id => id == PictureId ? new MediaItem(PictureId, "Harbour", "news", "image/png", false, 2048, 640, 480, null, null, Picture)
            : id == VideoId ? new MediaItem(VideoId, "Launch", "news", "video/webm", true, 5 * 1024 * 1024, null, null, null, null)
            : null,
        key => key);

    [Fact]
    public void PictureCarriesItsDownloadedBytes() =>
        Assert.Same(Picture, Builder.Build($"![Harbour](media:{PictureId:D})").OfType<ContentPreviewPicture>().Single().Content);

    [Fact]
    public void VideoIsDescribedWithItsPlaySettings() =>
        Assert.Equal(
            "Launch · video/webm · 5 MB · media.autoplay · media.loop",
            Builder.Build($"![Launch](media:{VideoId:D}?loop&autoplay)").OfType<ContentPreviewVideo>().Single().Description);

    [Fact]
    public void ImageFromOutsideTheLibraryIsAProblem() =>
        Assert.Equal("errors.externalImage", Builder.Build("![Logo](http://example.com/logo.png)").OfType<ContentPreviewProblem>().Single().Message);

    [Fact]
    public void MediaNotInTheLibraryIsAProblem() =>
        Assert.Equal("errors.unknownMedia", Builder.Build($"![Gone](media:{Guid.NewGuid():D})").OfType<ContentPreviewProblem>().Single().Message);
}
