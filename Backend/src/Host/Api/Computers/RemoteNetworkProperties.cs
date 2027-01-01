namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>A network that the signed-in one bridges to.</summary>
/// <param name="ProtectionLevel">The network's level, without what the bridge adds; only while the game settings show levels to
/// hackers (SPEC-26).</param>
public sealed record RemoteNetworkProperties(Guid NetworkId, string Name, int? ProtectionLevel);
