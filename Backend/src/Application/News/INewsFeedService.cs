namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>The news a signed-in character reads (WEBFORM-36): only stories active now on its network.</summary>
public interface INewsFeedService
{
    Task<NewsFeed> GetFeedAsync(NewsReader reader, CancellationToken cancellationToken = default);

    /// <returns>The story, or <see langword="null"/> when it is not active now on the reader's network.</returns>
    Task<NewsFeedStory?> GetStoryAsync(NewsReader reader, Guid storyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records that the character read <paramref name="version"/> of the story, on every device. A version already read
    /// changes nothing, and a story edited since that version stays unread.
    /// </summary>
    /// <returns>The feed after the change, or <see langword="null"/> when the story is not active now on the reader's
    /// network.</returns>
    Task<NewsFeed?> MarkReadAsync(NewsReader reader, Guid storyId, long version,
        CancellationToken cancellationToken = default);
}
