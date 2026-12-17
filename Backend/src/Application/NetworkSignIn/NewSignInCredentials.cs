namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <param name="AccessCode">The access card's code, typed in any case, with or without hyphens and spaces.</param>
public sealed record NewSignInCredentials(string AccessCode, string UserName, string Password);
