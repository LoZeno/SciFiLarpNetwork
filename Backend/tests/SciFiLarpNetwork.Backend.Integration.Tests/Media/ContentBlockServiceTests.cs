using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Media;

/// <summary>The kind of each picture and video in a text comes from the media library (WEBFORM-34).</summary>
[Collection("Media database")]
public sealed class ContentBlockServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly NewsTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PictureIsFoundInTheLibrary()
    {
        var picture = await _data.UploadPictureAsync();

        Assert.Equal(
            new ContentMediaBlock(picture.MediaId, ContentMediaKind.Picture, picture.Name, ContentVideoOptions.None, 0),
            await BuildAsync(NewsTestData.Embed(picture)));
    }

    [Fact]
    public async Task VideoIsFoundInTheLibraryWithItsOptions()
    {
        var video = await _data.UploadVideoAsync();

        Assert.Equal(
            new ContentMediaBlock(video.MediaId, ContentMediaKind.Video, video.Name, ContentVideoOptions.Loop, 0),
            await BuildAsync(NewsTestData.Embed(video, "loop")));
    }

    [Fact]
    public async Task MediaOutsideTheLibraryIsAProblem() =>
        Assert.Equal(
            new ContentProblemBlock(ContentBlockProblem.UnknownMedia, 0),
            await BuildAsync($"![Dock](media:{Guid.NewGuid():D})"));

    private async Task<ContentBlock> BuildAsync(string body) =>
        (await factory.Services.GetRequiredService<IContentBlockService>()
            .BuildAsync(body, TestContext.Current.CancellationToken)).Single();
}
