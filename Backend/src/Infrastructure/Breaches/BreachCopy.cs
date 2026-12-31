using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>All that a stolen copy holds.</summary>
/// <param name="Source">What the copy is made from, for the hacking log. The datapad file does not keep it.</param>
public sealed record BreachCopy(string Title, string Body, BreachedItem Source);
