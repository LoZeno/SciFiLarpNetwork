namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="NextChangeInSeconds">When to read the news again, because a story starts or ends then; absent when
/// nothing is coming.</param>
public sealed record BreachNewsProperties(int? NextChangeInSeconds);
