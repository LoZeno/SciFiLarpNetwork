namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="Label">The Storage's address, as in the list of nodes.</param>
public sealed record BreachFilesProperties(Guid NodeId, string Label);
