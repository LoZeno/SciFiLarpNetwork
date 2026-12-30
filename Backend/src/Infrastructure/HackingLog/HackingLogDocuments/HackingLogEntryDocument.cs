using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingLog;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;

/// <summary>
/// One entry of the hacking log. It never holds a plug code, an access code, a message title, or the body of a message, file
/// or story.
/// </summary>
/// <param name="Id">The id of the event the entry tells about.</param>
/// <param name="Sequence">The place of that event in the event store, which orders entries of the same moment.</param>
public sealed record HackingLogEntryDocument(
    Guid Id,
    long Sequence,
    DateTimeOffset OccurredAtUtc,
    HackingLogEntryKind Kind,
    HackingTarget Target,
    Guid TargetId,
    string TargetName,
    string NormalizedTargetName)
{
    /// <summary>
    /// The moment that decides which event and game day the entry is listed under. For the end of a challenge it is the
    /// start, because a challenge cut off by the end of a game day ends at the first moment of the next.
    /// </summary>
    public DateTimeOffset ListedUnderUtc { get; init; } = OccurredAtUtc;

    /// <summary>The character who acted or, in an entry nobody made, the character it is about.</summary>
    public Guid? CharacterId { get; init; }

    /// <summary>The recorded actor, when a game master acted.</summary>
    public string? AdministratorId { get; init; }

    public Guid? NetworkId { get; init; }

    public Guid? DeviceId { get; init; }

    /// <summary>The network breach the entry is part of.</summary>
    public Guid? BreachId { get; init; }

    /// <summary>The datapad the target is, is in, or was copied to.</summary>
    public Guid? DatapadId { get; init; }

    public Guid? ChallengeId { get; init; }

    public ChallengeFailure? Failure { get; init; }

    public int? Difficulty { get; init; }

    public int? CharacterLevel { get; init; }

    public string? PlugName { get; init; }

    /// <summary>The target's own level before it was given a new one.</summary>
    public int? OldLevel { get; init; }

    /// <summary>The level the target was given.</summary>
    public int? NewLevel { get; init; }
}
