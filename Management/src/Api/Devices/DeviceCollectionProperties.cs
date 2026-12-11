namespace SciFiLarpNetwork.Management.Api.Devices;

internal sealed record DeviceCollectionProperties(
    string Title,
    string? DefaultNetworkName,
    IReadOnlyList<DeviceNetworkChoiceProperties> NetworkChoices);
