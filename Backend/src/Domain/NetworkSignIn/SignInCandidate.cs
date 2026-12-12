namespace SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

/// <summary>What the sign-in rules need to know about the character the credentials name.</summary>
/// <param name="CharacterActive">The character is Active and not archived.</param>
/// <param name="PlayerActive">The character's player is Active and not archived.</param>
/// <param name="RegisteredToday">The character is registered for the current game day of the credentials' event.</param>
/// <param name="Networks">Every network the character has, the default network included when it has it.</param>
public sealed record SignInCandidate(
    bool CharacterActive,
    bool PlayerActive,
    bool RegisteredToday,
    IReadOnlySet<Guid> Networks);
