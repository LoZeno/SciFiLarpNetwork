using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.News;

/// <summary>Rules for the news feed players read (WEBFORM-36).</summary>
public static class NewsFeedRules
{
    /// <summary>The longest wait before a client reads the feed again, so no wait overflows a browser timer.</summary>
    public static readonly TimeSpan MaximumWait = TimeSpan.FromHours(1);

    private static readonly Guid ReadMarkNamespace = new("3c1b7e52-0d8f-4a96-b7e4-51f2a9c6d083");

    /// <summary>The stream of one character's read marks on one story.</summary>
    public static Guid ReadMarkId(Guid characterId, Guid storyId) =>
        NameBasedIds.Create(ReadMarkNamespace, $"{characterId:D}/{storyId:D}");

    /// <summary>
    /// Whole seconds from <paramref name="now"/> until <paramref name="nextChange"/>, rounded up so a client that waits
    /// them finds the change made, and at most <see cref="MaximumWait"/>.
    /// </summary>
    public static int SecondsUntil(DateTimeOffset nextChange, DateTimeOffset now) =>
        (int)Math.Ceiling(Math.Min((nextChange - now).TotalSeconds, MaximumWait.TotalSeconds));
}
