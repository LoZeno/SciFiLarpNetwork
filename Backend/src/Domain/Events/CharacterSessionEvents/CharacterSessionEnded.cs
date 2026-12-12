using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

/// <summary>A character session ended, by the device or, on a later request, by the server's session check.</summary>
/// <param name="Refusal">The sign-in rule that failed when <paramref name="Reason"/> is
/// <see cref="CharacterSessionEndReason.Refused"/>; otherwise <see langword="null"/>.</param>
/// <param name="OccurredAtUtc">When the end was recorded; for the server's check, the request that found it.</param>
public sealed record CharacterSessionEnded(
    Guid SessionId,
    CharacterSessionEndReason Reason,
    SignInRefusal? Refusal,
    DateTimeOffset OccurredAtUtc);
