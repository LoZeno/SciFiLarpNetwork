using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications.CardIdentificationDocuments;

/// <summary>A character's latest identification; starting another one replaces it.</summary>
/// <param name="Card">What is on the card, or <see langword="null"/> when the character cannot identify it.</param>
/// <param name="RecentStarts">When the character's latest identifications started, oldest first, for the limit of starts.</param>
public sealed record CardIdentificationDocument(
    Guid Id,
    Guid IdentificationId,
    Guid CharacterSessionId,
    CopySubjectKind CardKind,
    IdentifiedCard? Card,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset ReadyAtUtc,
    bool IsStopped,
    IReadOnlyList<DateTimeOffset> RecentStarts);
