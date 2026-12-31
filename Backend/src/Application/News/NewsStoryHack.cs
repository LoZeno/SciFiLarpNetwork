namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>What hackers did to a story since an administrator last wrote its text.</summary>
/// <param name="EarlierTitle">The title before the first of their changes.</param>
/// <param name="EarlierBody">The Markdown body before the first of their changes.</param>
/// <param name="Changes">Who changed the story, each once, the latest change first.</param>
public sealed record NewsStoryHack(string EarlierTitle, string EarlierBody, IReadOnlyList<NewsStoryHackerChange> Changes);
