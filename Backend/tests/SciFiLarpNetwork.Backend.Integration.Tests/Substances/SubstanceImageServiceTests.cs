using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

[Collection("Backend database integration")]
public sealed class SubstanceImageServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly SubstanceTestData data = new(factory);

    private static CancellationToken Token => SubstanceTestData.Token;

    private string SubstanceImagesFolder => Path.Combine(factory.MediaRootPath, "SubstanceImages");

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task UploadedPictureIsStoredInTheSubstanceImagesFolder()
    {
        var substance = await data.SubstanceAsync("Antidote");

        var result = await data.Images.SetImageAsync(substance.SubstanceId, substance.Version, ItemTestImages.Png(), Token);

        Assert.True(File.Exists(Path.Combine(SubstanceImagesFolder, result.Value!.ImageId!.Value.ToString("D"))));
    }

    [Fact]
    public async Task ReplacedPictureIsStillServed()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var first = (await data.Images.SetImageAsync(substance.SubstanceId, substance.Version, ItemTestImages.Png(), Token)).Value!;
        await data.Images.SetImageAsync(substance.SubstanceId, first.Version, ItemTestImages.Png(2048), Token);

        var image = await data.Images.GetImageAsync(first.ImageId!.Value, Token);

        Assert.Equal(("image/png", 1024), (image!.MediaType, image.Content.Length));
    }

    [Fact]
    public async Task RemovedPictureLeavesTheSubstanceWithoutOne()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var withImage = (await data.Images.SetImageAsync(substance.SubstanceId, substance.Version, ItemTestImages.Png(), Token)).Value!;

        var result = await data.Images.RemoveImageAsync(substance.SubstanceId, withImage.Version, Token);

        Assert.Null(result.Value!.ImageId);
    }

    [Fact]
    public async Task PictureLargerThanTwoMegabytesIsRefused()
    {
        var substance = await data.SubstanceAsync("Antidote");

        var result = await data.Images.SetImageAsync(substance.SubstanceId, substance.Version,
            ItemTestImages.Png(2 * 1024 * 1024 + 1), Token);

        Assert.Equal(SubstanceOutcome.ImageTooLarge, result.Outcome);
    }

    [Fact]
    public async Task ContentThatIsNoPictureIsRefused()
    {
        var substance = await data.SubstanceAsync("Antidote");

        var result = await data.Images.SetImageAsync(substance.SubstanceId, substance.Version, "<svg></svg>"u8.ToArray(), Token);

        Assert.Equal(SubstanceOutcome.InvalidImage, result.Outcome);
    }

    [Fact]
    public async Task StaleUploadLeavesNoFileBehind()
    {
        var substance = await data.SubstanceAsync("Antidote");
        await data.Substances.ArchiveSubstanceAsync(substance.SubstanceId, Token);

        var result = await data.Images.SetImageAsync(substance.SubstanceId, substance.Version, ItemTestImages.Png(), Token);

        Assert.Equal((SubstanceOutcome.StaleVersion, false),
            (result.Outcome, Directory.Exists(SubstanceImagesFolder) && Directory.EnumerateFiles(SubstanceImagesFolder).Any()));
    }

    [Fact]
    public async Task UnknownPictureIsNotFound()
    {
        Assert.Null(await data.Images.GetImageAsync(Guid.NewGuid(), Token));
    }
}
