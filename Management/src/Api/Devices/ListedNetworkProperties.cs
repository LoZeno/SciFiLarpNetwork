namespace SciFiLarpNetwork.Management.Api.Devices;

/// <summary>A network a device or a registration code holds; a disabled one is still listed.</summary>
internal sealed record ListedNetworkProperties(Guid NetworkId, string Name, string Theme, bool IsEnabled);
