namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <param name="DisplayName">The start, end, title, author, and status, whether a hacker planted or changed it, and
/// whether it is flagged as fake.</param>
public sealed record NewsStoryListItem(Guid StoryId, string Href, string DisplayName);
