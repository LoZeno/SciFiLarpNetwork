using SciFiLarpNetwork.Management.Themes;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>A network shown in a device or code row, filled with its theme colour.</summary>
/// <param name="Title">The network name, followed by the disabled mark when the network is disabled.</param>
public sealed record DeviceNetworkTag(string Title, NetworkThemeLook Look, bool IsEnabled);
