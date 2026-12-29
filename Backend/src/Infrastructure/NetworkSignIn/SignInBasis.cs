namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>What a session was opened with, which must keep holding while it lasts.</summary>
/// <param name="NetworkId">The network the character must have; <see langword="null"/> when it needs none.</param>
/// <param name="AccessCodeId">The card used; <see langword="null"/> for credentials.</param>
/// <param name="CredentialsId">The credentials used; <see langword="null"/> for a card.</param>
internal sealed record SignInBasis(
    Guid CharacterId,
    Guid? NetworkId,
    Guid EventId,
    DateOnly GameDay,
    Guid? AccessCodeId,
    long? AccessCodeVersion,
    Guid? CredentialsId);
