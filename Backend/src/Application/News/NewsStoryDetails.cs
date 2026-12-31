using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="Status">Compared with the current time.</param>
/// <param name="Media">The library media the body uses, in the order they first appear, then those only the earlier text
/// of <paramref name="Hack"/> uses.</param>
/// <param name="SavedBy">The user name of the administrator who last saved the story, the name of the hacker who did, or the
/// recorded actor.</param>
/// <param name="Version">The story version an edit must be based on.</param>
/// <param name="Hack">The mark that hackers changed the story; <see langword="null"/> without one.</param>
/// <param name="Byline">Who players see as the author; <see langword="null"/> when that is <paramref name="Author"/>.</param>
/// <param name="Planting">How a hacker planted the story; <see langword="null"/> for an administrator's story.</param>
/// <param name="FakeFlag">Who flagged the story as fake; <see langword="null"/> when it is not flagged.</param>
public sealed record NewsStoryDetails(
    Guid StoryId,
    NewsNetwork Network,
    NewsCharacter Author,
    string Title,
    string Body,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int HackingDifficulty,
    NewsStoryStatus Status,
    IReadOnlyList<MediaSummary> Media,
    DateTimeOffset SavedAtUtc,
    string? SavedBy,
    long Version,
    NewsStoryHack? Hack,
    string? Byline,
    NewsStoryPlanting? Planting,
    NewsStoryFlag? FakeFlag);
