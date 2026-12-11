using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>Builds the Siren representations of the current device, its networks and the registration screen.</summary>
internal sealed class DeviceResources(IApplicationText text, string pathBase)
{
    private const string JsonType = "application/json";

    public string DevicePath => $"{pathBase}/api/v1/device";

    public string RegistrationPath => $"{DevicePath}/registration";

    public string NetworkPath(Guid networkId) => $"{DevicePath}/networks/{networkId:D}";

    /// <summary>Default network first, then the others in name order.</summary>
    public static IEnumerable<NetworkSummary> InScreenOrder(IEnumerable<NetworkSummary> networks) =>
        networks.OrderByDescending(network => network.IsDefault).ThenBy(network => network.Name, StringComparer.CurrentCulture);

    public SirenEntity<CurrentDeviceProperties> Current(DeviceSummary device, IEnumerable<NetworkSummary> enabledNetworks) =>
        new()
        {
            Class = ["device"],
            Properties = new CurrentDeviceProperties(device.Name),
            Entities = InScreenOrder(enabledNetworks.Where(network => device.NetworkIds.Contains(network.NetworkId)))
                .Select(network => new SirenSubEntity
                {
                    Rel = [SirenRelations.Network],
                    Class = ["device-network"],
                    Href = NetworkPath(network.NetworkId),
                    Properties = SirenJson.ToElement(Properties(network)),
                    Links = BackgroundImageLinks(network)
                })
                .ToArray(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = DevicePath },
                new SirenLink { Rel = ["up"], Href = $"{pathBase}/api/v1" }
            ]
        };

    public SirenEntity<DeviceNetworkProperties> Network(NetworkSummary network) =>
        new()
        {
            Class = ["device-network"],
            Properties = Properties(network),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = NetworkPath(network.NetworkId) },
                new SirenLink { Rel = [SirenRelations.Device], Href = DevicePath },
                .. BackgroundImageLinks(network) ?? []
            ]
        };

    private SirenLink[]? BackgroundImageLinks(NetworkSummary network) =>
        network.BackgroundImage is { } image
            ?
            [
                new SirenLink
                {
                    Rel = [SirenRelations.BackgroundImage],
                    Href = $"{NetworkPath(network.NetworkId)}/background-image",
                    Type = image.MediaType
                }
            ]
            : null;

    /// <summary>
    /// A new device gets the register action; a registered device gets its name and its enabled networks, read-only.
    /// </summary>
    public SirenEntity<DeviceRegistrationProperties> Registration(
        DeviceSummary? device,
        IReadOnlyList<NetworkSummary> enabledNetworks) =>
        new()
        {
            Class = ["device-registration"],
            Properties = new DeviceRegistrationProperties(
                device is null ? null : new DeviceProperties(device.DeviceId, device.Name, device.NetworkIds, device.Version)),
            Entities = device is null
                ? []
                : InScreenOrder(enabledNetworks.Where(network => device.NetworkIds.Contains(network.NetworkId)))
                    .Select(network => new SirenSubEntity
                    {
                        Rel = [SirenRelations.Network],
                        Class = ["device-network"],
                        Properties = SirenJson.ToElement(Properties(network))
                    })
                    .ToArray(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = RegistrationPath },
                new SirenLink { Rel = [SirenRelations.Device], Href = DevicePath }
            ],
            Actions = device is null ? [RegisterAction()] : null
        };

    private SirenAction RegisterAction() =>
        new()
        {
            Name = "register-device",
            Href = RegistrationPath,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("deviceRegistration.register"),
            Fields =
            [
                new SirenField { Name = "code", Type = "text", Title = text.GetLocalizedText("deviceRegistration.code") },
                new SirenField { Name = "name", Type = "text", Title = text.GetLocalizedText("deviceRegistration.deviceName") }
            ]
        };

    public static DeviceNetworkProperties Properties(NetworkSummary network) =>
        new(network.NetworkId, network.Code, network.Name, network.Theme, network.IsDefault);
}
