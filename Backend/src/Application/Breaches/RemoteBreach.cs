using SciFiLarpNetwork.Backend.Application.Networks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>An open breach made through a bridge (SPEC-50).</summary>
/// <param name="Network">The breached network, which is not the one the hacker is signed in to.</param>
public sealed record RemoteBreach(HackingSession Session, NetworkSummary Network);
