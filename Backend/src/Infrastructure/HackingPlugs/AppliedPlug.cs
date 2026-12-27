using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <param name="EffectiveLevel">The level to play the challenge with. A guarantee plug wins without playing.</param>
public sealed record AppliedPlug(Guid PlugId, string Name, PlugPower Power, decimal EffectiveLevel);
