using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>Either the applied plug or why it was refused.</summary>
public sealed record PlugApplication(AppliedPlug? Plug, PlugUseRefusal? Refusal);
