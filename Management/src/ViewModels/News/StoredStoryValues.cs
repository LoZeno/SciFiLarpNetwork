using SciFiLarpNetwork.Management.Api.News;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;

namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <summary>What the server holds of a story that is edited, to tell what the user changed from what they left alone.</summary>
/// <param name="Byline"><see langword="null"/> for a story that was not planted.</param>
internal sealed record StoredStoryValues(
    NetworkChoice Network,
    CharacterChoice Author,
    string Title,
    string Body,
    string? Byline,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int HackingDifficulty)
{
    internal static StoredStoryValues Of(NewsStoryDetailsProperties story, NetworkChoice network, CharacterChoice author) =>
        new(network, author, story.Title, story.Body, story.Byline, story.StartsAtUtc, story.EndsAtUtc, story.HackingDifficulty);
}
