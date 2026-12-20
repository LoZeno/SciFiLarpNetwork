using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;

/// <summary>
/// Turns a story body into the blocks the preview draws: the shared blocks, with the library's details of each picture
/// and video and each problem in the user's language.
/// </summary>
public sealed class ContentPreviewBuilder(Func<Guid, MediaItem?> findMedia, Func<string, string> translate)
{
    public IReadOnlyList<ContentBlock> Build(string body) => [.. new ContentBlockBuilder(KindOf).Build(body).Select(Detail)];

    private ContentMediaKind? KindOf(Guid mediaId) =>
        findMedia(mediaId) is { } media ? media.IsVideo ? ContentMediaKind.Video : ContentMediaKind.Picture : null;

    private ContentBlock Detail(ContentBlock block) => block switch
    {
        ContentMediaBlock media => MediaBlock(media),
        ContentProblemBlock { Problem: ContentBlockProblem.ExternalImage } => new ContentPreviewProblem(translate("errors.externalImage"), block.Indent),
        ContentProblemBlock => UnknownMedia(block.Indent),
        _ => block
    };

    private ContentBlock MediaBlock(ContentMediaBlock block)
    {
        if (findMedia(block.MediaId) is not { } media)
        {
            return UnknownMedia(block.Indent);
        }

        return block.Kind == ContentMediaKind.Video
            ? new ContentPreviewVideo(media.MediaId, block.Text, DescribeVideo(media, block.Options), block.Indent)
            : new ContentPreviewPicture(media.MediaId, block.Text, media.PictureContent, block.Indent);
    }

    private ContentPreviewProblem UnknownMedia(int indent) => new(translate("errors.unknownMedia"), indent);

    private string DescribeVideo(MediaItem media, ContentVideoOptions options)
    {
        var settings = new List<string>();
        if (options.HasFlag(ContentVideoOptions.Autoplay))
        {
            settings.Add(translate("media.autoplay"));
        }

        if (options.HasFlag(ContentVideoOptions.Loop))
        {
            settings.Add(translate("media.loop"));
        }

        if (options.HasFlag(ContentVideoOptions.Controls))
        {
            settings.Add(translate("media.controls"));
        }

        string[] parts = [media.Name, media.MediaType, MediaSizes.Format(media.ByteCount), .. settings];
        return string.Join(" · ", parts);
    }
}
