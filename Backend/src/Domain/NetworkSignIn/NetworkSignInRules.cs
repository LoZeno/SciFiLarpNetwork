namespace SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

/// <summary>Who may sign in to a network (SPEC-43). The device check comes before these rules.</summary>
public static class NetworkSignInRules
{
    /// <param name="candidate">The character the credentials name, or <see langword="null"/> when they name none.</param>
    /// <param name="networkId">The network being signed in to.</param>
    /// <returns>The first reason that applies, or <see langword="null"/> when the character may sign in.</returns>
    public static SignInRefusal? Check(SignInCandidate? candidate, Guid networkId) =>
        candidate switch
        {
            null => SignInRefusal.NotRecognised,
            { CharacterActive: false } or { PlayerActive: false } => SignInRefusal.NotActive,
            { RegisteredToday: false } => SignInRefusal.NotRegisteredToday,
            _ when !candidate.Networks.Contains(networkId) => SignInRefusal.NetworkNotAllowed,
            _ => null
        };
}
