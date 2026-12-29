namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// A breach that was open when the request was checked. The caller takes every value from the checked session, never from
/// the request.
/// </summary>
/// <param name="CharacterId">The hacker.</param>
/// <param name="NetworkId">The breached network.</param>
public sealed record OpenBreach(Guid BreachId, Guid CharacterId, Guid NetworkId);
