using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

/// <summary>Everything a hacking plug card prints about one plug.</summary>
/// <param name="RemainingUses"><see langword="null"/> for a permanent plug.</param>
/// <param name="Code">The code as printed, in groups of four, or the sample code for a preview.</param>
public sealed record PlugCard(string Name, PlugPower Power, PlugUsageMode UsageMode, int? RemainingUses, string Code);
