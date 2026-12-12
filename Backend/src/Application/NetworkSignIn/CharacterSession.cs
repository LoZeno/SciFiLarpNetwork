namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>A character signed in to one network on one registered device, until its game day ends.</summary>
public sealed record CharacterSession(
    Guid SessionId,
    Guid CharacterId,
    string? Title,
    string Name,
    Guid NetworkId,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc);
