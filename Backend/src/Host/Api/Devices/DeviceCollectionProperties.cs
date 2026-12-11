namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="DefaultNetworkName">The default network's name for the network hint, or <see langword="null"/> when
/// no enabled network is the default.</param>
/// <param name="NetworkChoices">The enabled networks, default first and then by name, for the network dialogs.</param>
public sealed record DeviceCollectionProperties(
    string Title,
    string? DefaultNetworkName,
    IReadOnlyList<DeviceNetworkProperties> NetworkChoices);
