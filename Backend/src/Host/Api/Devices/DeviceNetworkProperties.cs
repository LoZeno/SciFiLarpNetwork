using SciFiLarpNetwork.Backend.Domain.Networks;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="IsSelected">On the registration screen, whether the network starts selected.</param>
public sealed record DeviceNetworkProperties(
    Guid NetworkId,
    string Code,
    string Name,
    NetworkTheme Theme,
    bool IsDefault,
    bool? IsSelected = null);
