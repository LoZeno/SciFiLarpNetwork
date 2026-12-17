namespace SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

/// <summary>A character's current sign-in credentials; the password verifier is kept apart, in
/// <see cref="CharacterPasswordDocument"/>.</summary>
public sealed record CharacterCredentials(Guid CredentialsId, string UserName);
