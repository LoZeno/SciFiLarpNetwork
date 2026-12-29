using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <param name="Refusal">The rule that stopped holding, for <see cref="HackingSessionEndReason.Refused"/>.</param>
/// <param name="OccurredAtUtc">
/// When the session was over. For one that expired or fell silent it is that moment, also when the server noticed later.
/// </param>
public sealed record HackingSessionEnded(
    Guid SessionId,
    Guid CharacterId,
    Guid DeviceId,
    HackingSessionEndReason Reason,
    SignInRefusal? Refusal,
    DateTimeOffset OccurredAtUtc);
