using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="Author">The real author. For game masters only when <paramref name="IsPlanted"/> (SPEC-56).</param>
/// <param name="DisplayAuthor">Who players see as the author: the byline, else the author character's name now, or
/// <see langword="null"/> when that character cannot be found.</param>
/// <param name="Status">Compared with the current time.</param>
/// <param name="IsChangedByHacker">For game masters only: no answer to a player may tell it (WEBFORM-14).</param>
/// <param name="IsPlanted">For game masters only: no answer to a player may tell it (SPEC-56).</param>
/// <param name="IsFlaggedAsFake">Every reader sees it (SPEC-71).</param>
public sealed record NewsStorySummary(
    Guid StoryId,
    Guid NetworkId,
    NewsCharacter Author,
    string? DisplayAuthor,
    string Title,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    NewsStoryStatus Status,
    bool IsChangedByHacker,
    bool IsPlanted,
    bool IsFlaggedAsFake);
