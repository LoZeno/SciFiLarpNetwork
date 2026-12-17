using SciFiLarpNetwork.Backend.Application.AccessCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>Whom a checked access code or username and password names, and what it was checked against.</summary>
/// <param name="EventId">The event with the current game day, or <see langword="null"/> when the character is not
/// registered for one.</param>
/// <param name="Card">The card used; <see langword="null"/> for a username and password.</param>
/// <param name="CredentialsId">The credentials used; <see langword="null"/> for an access card.</param>
internal sealed record SignInProof(Guid CharacterId, Guid? EventId, PrintedAccessCard? Card, Guid? CredentialsId);
