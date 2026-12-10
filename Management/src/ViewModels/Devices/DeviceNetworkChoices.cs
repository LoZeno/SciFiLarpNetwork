using SciFiLarpNetwork.Management.Api.Devices;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>The enabled networks an administrator can choose, default first, and the default network's name.</summary>
internal sealed record DeviceNetworkChoices(IReadOnlyList<DeviceNetworkChoiceProperties> Networks, string? DefaultNetworkName);
