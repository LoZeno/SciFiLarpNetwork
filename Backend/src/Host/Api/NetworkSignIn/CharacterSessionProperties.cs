namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <param name="SessionId">Tells one session from the next; it is not the session token and gives no access.</param>
/// <param name="InboxAddress">The address of the character's inbox in this network, when it has an open one.</param>
/// <param name="ExpiresAtUtc">When the session's game day ends, and the session with it.</param>
public sealed record CharacterSessionProperties(
    Guid SessionId,
    string? Title,
    string Name,
    string? InboxAddress,
    Guid NetworkId,
    string NetworkCode,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc);
