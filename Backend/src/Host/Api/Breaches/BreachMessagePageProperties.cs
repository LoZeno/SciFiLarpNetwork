namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="Label">The inbox's address, as in the list of nodes.</param>
public sealed record BreachMessagePageProperties(Guid NodeId, string Label, int PageNumber, int PageCount, long TotalCount);
