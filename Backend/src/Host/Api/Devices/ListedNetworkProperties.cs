using SciFiLarpNetwork.Backend.Domain.Networks;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>A network on a registered device's list or a registration code; a disabled one stays listed.</summary>
public sealed record ListedNetworkProperties(Guid NetworkId, string Name, NetworkTheme Theme, bool IsEnabled);
