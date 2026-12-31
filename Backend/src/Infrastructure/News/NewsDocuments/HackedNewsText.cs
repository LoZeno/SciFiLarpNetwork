namespace SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

/// <summary>The mark of a story changed by hackers, with its text from before the first of their changes.</summary>
/// <param name="MediaIds">The library media of that text. They count as in use, so the text can always be put back.</param>
/// <param name="Hackers">Who changed the story since, each once, the latest change first.</param>
public sealed record HackedNewsText(string Title, string Body, Guid[] MediaIds, NewsStoryHacker[] Hackers);
