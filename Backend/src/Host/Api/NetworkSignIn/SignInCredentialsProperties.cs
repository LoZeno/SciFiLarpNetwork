namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>The credentials were saved.</summary>
/// <param name="SignInRefusal">The error code of the rule that refused signing in with them, or <see langword="null"/>
/// when the character is now signed in.</param>
public sealed record SignInCredentialsProperties(string UserName, string? SignInRefusal);
