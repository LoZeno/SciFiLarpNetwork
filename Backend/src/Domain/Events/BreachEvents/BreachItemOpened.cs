using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>
/// A folder, file or message of an open node opened to the hacker by a won challenge, or a file or message without a lock of its own was read
/// for the first time in the breach.
/// </summary>
/// <param name="NodeVersion">The version of the node whose lock was beaten. A later raise or move closes the item.</param>
/// <param name="ChallengeId">The won challenge; <see langword="null"/> when none was needed.</param>
public sealed record BreachItemOpened(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    BreachedItem Item,
    long NodeVersion,
    Guid? ChallengeId,
    DateTimeOffset OccurredAtUtc);
