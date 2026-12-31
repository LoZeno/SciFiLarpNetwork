using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

/// <param name="MediaIds">The library media the body uses, each once, in the order they first appear.</param>
/// <param name="SavedBy">The recorded actor of the last save: an administrator account identifier, or the
/// character identifier of a hacker.</param>
public sealed record NewsStoryDocument(
    Guid Id,
    Guid NetworkId,
    Guid AuthorId,
    string Title,
    string Body,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int HackingDifficulty,
    Guid[] MediaIds,
    DateTimeOffset SavedAtUtc,
    string? SavedBy)
{
    /// <summary>The mark that hackers changed the title or body; <see langword="null"/> when the text is an administrator's.</summary>
    public HackedNewsText? Hack { get; init; }

    /// <summary>Who players see as the author; <see langword="null"/> when that is the author character.</summary>
    public string? Byline { get; init; }

    /// <summary>The mark that a hacker planted the story; <see langword="null"/> for an administrator's story.</summary>
    public PlantedNews? Planting { get; init; }

    /// <summary>The mark that the story was proved fake; <see langword="null"/> without one.</summary>
    public FakeNewsFlag? FakeFlag { get; init; }

    /// <summary>
    /// The version before the flag was first set or removed since the last other change; <see langword="null"/> when that
    /// change is the latest.
    /// </summary>
    public long? VersionBeforeFlagging { get; init; }

    /// <summary>
    /// The version that players know. A flag does not change it, so it makes no story unread and no hacker's text stale.
    /// </summary>
    [JsonIgnore]
    public long PlayerVersion => VersionBeforeFlagging ?? Version;

    /// <summary>The story stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    public bool IsActiveOn(Guid networkId, DateTimeOffset time) =>
        NetworkId == networkId && NewsStoryTimes.IsActiveAt(StartsAtUtc, EndsAtUtc, NewsStoryTimes.ToStoredPrecision(time));
}
