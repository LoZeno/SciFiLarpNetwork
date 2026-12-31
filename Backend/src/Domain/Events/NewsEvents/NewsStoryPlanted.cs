namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>A hacker put a fake story in a breached network, under a made-up name (SPEC-56). It starts the story.</summary>
/// <param name="CharacterId">The hacker, who is the real author. No answer to a player may tell it.</param>
/// <param name="Byline">Who players see as the author.</param>
/// <param name="Body">The Markdown body exactly as typed. It has no pictures or videos.</param>
/// <param name="HackingDifficulty">The network's protection level and the planting bonus at that moment.</param>
/// <param name="ChallengeDifficulty">What the challenge was worth when it was won.</param>
/// <param name="HackerLevel">The hacker's hacking level when the challenge was won.</param>
/// <param name="ChallengeId">The won challenge.</param>
public sealed record NewsStoryPlanted(
    Guid StoryId,
    Guid NetworkId,
    Guid CharacterId,
    string Byline,
    string Title,
    string Body,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int HackingDifficulty,
    int ChallengeDifficulty,
    int HackerLevel,
    Guid ChallengeId,
    DateTimeOffset OccurredAtUtc);
