namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A folder or file the hacker opened in the breach.</summary>
/// <param name="NodeVersion">The version of the node the item was opened at.</param>
/// <param name="IsHacked">Whether a won challenge opened it, and not only what holds it.</param>
public sealed record OpenedBreachItem(Guid ItemId, long NodeVersion, bool IsHacked);
