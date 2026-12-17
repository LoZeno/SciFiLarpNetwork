namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <param name="SessionId">Tells one session from the next; it is not the session token and gives no access.</param>
/// <param name="ExpiresAtUtc">When the session's game day ends, and the session with it.</param>
public sealed record CharacterSessionProperties(
    Guid SessionId,
    string? Title,
    string Name,
    Guid NetworkId,
    string NetworkCode,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc);
