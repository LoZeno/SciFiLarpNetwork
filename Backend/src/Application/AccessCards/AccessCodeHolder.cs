namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>The character an access code signs in as, and the event the code was printed for.</summary>
public sealed record AccessCodeHolder(Guid CharacterId, Guid EventId);
