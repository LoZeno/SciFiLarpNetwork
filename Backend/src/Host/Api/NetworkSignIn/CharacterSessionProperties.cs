namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <param name="ExpiresAtUtc">When the session's game day ends, and the session with it.</param>
public sealed record CharacterSessionProperties(
    string? Title,
    string Name,
    Guid NetworkId,
    string NetworkCode,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc);
