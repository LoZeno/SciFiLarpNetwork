namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

public enum SignInCredentialsOutcome
{
    Saved,
    InvalidUserName,
    InvalidPassword,

    /// <summary>The access code is malformed, unknown, replaced, or not valid on the current game day.</summary>
    AccessCodeNotRecognised,

    /// <summary>Another character has the username.</summary>
    UserNameAlreadyUsed,

    /// <summary>The character changed, or its card was printed again, at the same time; nothing was saved.</summary>
    ConcurrentChange,

    /// <summary>The database failed; nothing was saved.</summary>
    NotSaved
}
