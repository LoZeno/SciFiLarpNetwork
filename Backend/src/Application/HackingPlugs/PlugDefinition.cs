using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug.</param>
public sealed record PlugDefinition(string Name, PlugPower Power, PlugUsageMode UsageMode, int? RemainingUses);
