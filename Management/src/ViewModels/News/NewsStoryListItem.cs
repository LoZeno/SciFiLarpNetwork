namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <param name="DisplayName">The start, end, title, author, and status, and whether a hacker planted or changed it.</param>
public sealed record NewsStoryListItem(Guid StoryId, string Href, string DisplayName);
