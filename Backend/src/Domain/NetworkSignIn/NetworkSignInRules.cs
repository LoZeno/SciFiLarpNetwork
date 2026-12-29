namespace SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

/// <summary>Who may sign in to a network (SPEC-43). The device check comes before these rules.</summary>
public static class NetworkSignInRules
{
    /// <param name="candidate">The character the credentials name, or <see langword="null"/> when they name none.</param>
    /// <param name="networkId">
    /// The network being signed in to; <see langword="null"/> for a hacker with an access card, who needs to have no network
    /// (SPEC-68).
    /// </param>
    /// <returns>The first reason that applies, or <see langword="null"/> when the character may sign in.</returns>
    public static SignInRefusal? Check(SignInCandidate? candidate, Guid? networkId) =>
        candidate switch
        {
            null => SignInRefusal.NotRecognised,
            { CharacterActive: false } or { PlayerActive: false } => SignInRefusal.NotActive,
            { RegisteredToday: false } => SignInRefusal.NotRegisteredToday,
            _ when networkId is { } network && !candidate.Networks.Contains(network) => SignInRefusal.NetworkNotAllowed,
            _ => null
        };
}
