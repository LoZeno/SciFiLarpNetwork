using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.Events.CardIdentificationEvents;

/// <summary>
/// A character started to identify a card, which replaces the identification before it. The result and the wait are fixed
/// here, so a change to the item, the substance or the wait time never reaches a running identification.
/// </summary>
/// <param name="CharacterSessionId">The only session that may ask for the result.</param>
/// <param name="Card">What is on the card, or <see langword="null"/> when the character cannot identify it.</param>
public sealed record CardIdentificationStarted(
    Guid IdentificationId,
    Guid CharacterId,
    Guid CharacterSessionId,
    CopySubjectKind CardKind,
    Guid CopyId,
    IdentifiedCard? Card,
    int WaitSeconds,
    DateTimeOffset OccurredAtUtc);
