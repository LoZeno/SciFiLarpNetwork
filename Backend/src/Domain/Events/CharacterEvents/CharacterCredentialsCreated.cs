namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <summary>The character created its sign-in credentials, replacing any it had. The event never holds the password or
/// its verifier.</summary>
/// <param name="CredentialsId">Identifies this username and password; sessions opened with earlier ones end.</param>
public sealed record CharacterCredentialsCreated(
    Guid CharacterId,
    Guid CredentialsId,
    string UserName,
    DateTimeOffset OccurredAtUtc);
