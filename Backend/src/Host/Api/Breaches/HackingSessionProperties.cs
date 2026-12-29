namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>It says nothing about the hacker, not even to the hacker.</summary>
/// <param name="SessionId">Tells one session from the next; it is not the session token and gives no access.</param>
/// <param name="IsBreached">Whether the network is open.</param>
/// <param name="ExpiresAtUtc">When the session's game day ends, and the session with it.</param>
/// <param name="ProtectionLevel">The network's level, only while the game settings show levels to hackers (SPEC-26).</param>
public sealed record HackingSessionProperties(
    Guid SessionId,
    Guid NetworkId,
    string NetworkCode,
    bool IsBreached,
    DateTimeOffset ExpiresAtUtc,
    int? ProtectionLevel);
