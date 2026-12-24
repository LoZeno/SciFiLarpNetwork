using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="DisplayAuthor">Who players see as the author: the author character's name now, or
/// <see langword="null"/> when that character cannot be found.</param>
/// <param name="Status">Compared with the current time.</param>
public sealed record NewsStorySummary(
    Guid StoryId,
    Guid NetworkId,
    NewsCharacter Author,
    string? DisplayAuthor,
    string Title,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    NewsStoryStatus Status);
