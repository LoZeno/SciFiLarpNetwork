namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>What is on the card comes as an entity of its own, only once the wait is over.</summary>
/// <param name="SecondsLeft">The rest of the wait by the server's clock; 0 when the wait is over.</param>
public sealed record CardIdentificationProperties(Guid IdentificationId, DateTimeOffset StartedAtUtc, int SecondsLeft);
