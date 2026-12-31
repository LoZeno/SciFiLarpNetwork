using SciFiLarpNetwork.Management.Api.News;

namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <summary>What the server holds of a story that is edited, to tell what the user changed from what they left alone.</summary>
/// <param name="Byline"><see langword="null"/> for a story that was not planted.</param>
internal sealed record StoredStoryValues(
    string Title,
    string Body,
    string? Byline,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int HackingDifficulty)
{
    internal static StoredStoryValues Of(NewsStoryDetailsProperties story) =>
        new(story.Title, story.Body, story.Byline, story.StartsAtUtc, story.EndsAtUtc, story.HackingDifficulty);
}
