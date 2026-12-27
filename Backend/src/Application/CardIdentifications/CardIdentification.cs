using SciFiLarpNetwork.Backend.Domain.CardIdentifications;

namespace SciFiLarpNetwork.Backend.Application.CardIdentifications;

/// <param name="SecondsLeft">The rest of the wait by the server's clock, rounded up; 0 when the wait is over.</param>
/// <param name="Card">Set only when the wait is over.</param>
public sealed record CardIdentification(
    Guid IdentificationId,
    DateTimeOffset StartedAtUtc,
    int SecondsLeft,
    IdentifiedCard? Card);
