using SciFiLarpNetwork.Management.Api.Media;

namespace SciFiLarpNetwork.Management.Api.News;

/// <param name="Status"><c>scheduled</c>, <c>active</c>, or <c>expired</c>, compared with the server's time.</param>
/// <param name="Media">The library media used by the body, and by the text from before hackers changed it.</param>
/// <param name="Hack"><see langword="null"/> unless the text is a hacker's.</param>
/// <param name="Byline">Who players see as the author of a planted story; <see langword="null"/> for any other.</param>
/// <param name="Planting"><see langword="null"/> unless a hacker planted the story (SPEC-56).</param>
/// <param name="FakeFlag"><see langword="null"/> unless a character flagged the story as fake (SPEC-71).</param>
internal sealed record NewsStoryDetailsProperties(
    Guid StoryId,
    NewsNetworkProperties Network,
    NewsCharacterProperties Author,
    string Title,
    string Body,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int HackingDifficulty,
    string Status,
    IReadOnlyList<MediaProperties> Media,
    DateTimeOffset SavedAtUtc,
    string? SavedBy,
    long Version,
    NewsStoryHackProperties? Hack = null,
    string? Byline = null,
    NewsStoryPlantingProperties? Planting = null,
    NewsStoryFlagProperties? FakeFlag = null);
