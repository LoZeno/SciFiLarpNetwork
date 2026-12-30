namespace SciFiLarpNetwork.Management.Api.Players;

internal sealed record InboxProperties(Guid InboxId, Guid NetworkId, string Name, bool IsOpen, int ProtectionLevel);
