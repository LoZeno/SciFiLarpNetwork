using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Hacking;

public sealed class HackingPreviewTests
{
    [Fact]
    public void PreviewHasARowForEachLevelFromOneToEight() =>
        Assert.Equal(
        [
            new HackingPreviewRow(1, 5, 120, 56, 90, 30, 150, 750),
            new HackingPreviewRow(2, 6, 240, 68, 180, 60, 300, 900),
            new HackingPreviewRow(3, 7, 360, 80, 270, 90, 450, 900),
            new HackingPreviewRow(4, 8, 480, 92, 360, 120, 600, 900),
            new HackingPreviewRow(5, 9, 600, 104, 450, 150, 750, 900),
            new HackingPreviewRow(6, 10, 720, 116, 540, 180, 900, 900),
            new HackingPreviewRow(7, 11, 840, 128, 630, 210, 900, 900),
            new HackingPreviewRow(8, 12, 960, 140, 720, 240, 900, 900)
        ], HackingPreview.Of(HackingSettings.Default));
}
