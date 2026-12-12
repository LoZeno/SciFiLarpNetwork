namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>The character an access code signs in as, and the event the code was printed for.</summary>
/// <param name="Card">The printed card the code is on.</param>
public sealed record AccessCodeHolder(Guid CharacterId, Guid EventId, PrintedAccessCard Card);
