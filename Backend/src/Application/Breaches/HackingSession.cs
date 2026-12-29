namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>A hacker let in to the hacking access of a network on one device (SPEC-68). It is no character session.</summary>
/// <param name="CharacterName">Only for the server's own log: no answer to a hacker holds it.</param>
/// <param name="BreachId">The open breach; <see langword="null"/> until the network opens.</param>
public sealed record HackingSession(
    Guid SessionId,
    Guid CharacterId,
    string CharacterName,
    Guid NetworkId,
    Guid DeviceId,
    DateTimeOffset ExpiresAtUtc,
    Guid? BreachId);
