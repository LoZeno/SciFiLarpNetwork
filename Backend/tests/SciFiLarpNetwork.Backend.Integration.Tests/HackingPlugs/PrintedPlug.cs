using SciFiLarpNetwork.Backend.Application.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

/// <summary>A plug as it is after its card was printed, with the code on that card.</summary>
internal sealed record PrintedPlug(PlugSummary Plug, string Code);
