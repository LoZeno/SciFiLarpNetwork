using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.ContentBodies;

/// <summary>
/// Turns content Markdown into the blocks a client draws, with each picture or video looked up in the media library.
/// </summary>
public interface IContentBlockService
{
    Task<IReadOnlyList<ContentBlock>> BuildAsync(string body, CancellationToken cancellationToken = default);
}
