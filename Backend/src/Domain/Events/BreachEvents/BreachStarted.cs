using SciFiLarpNetwork.Backend.Domain.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>A network opened to a hacker.</summary>
/// <param name="NetworkName">The network's name at that moment, for the hacking log.</param>
/// <param name="NetworkLevel">The network's protection level at that moment.</param>
/// <param name="SessionId">The hacking session the breach was made in, and ends with.</param>
/// <param name="ChallengeId">The won challenge; <see langword="null"/> for a network without protection.</param>
/// <param name="Watch">What alerts and tracking need; missing in breaches stored before SPEC-70, which raise no alert.</param>
public sealed record BreachStarted(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    string NetworkName,
    int NetworkLevel,
    Guid DeviceId,
    Guid SessionId,
    Guid? ChallengeId,
    DateTimeOffset OccurredAtUtc,
    BreachWatch? Watch = null);
