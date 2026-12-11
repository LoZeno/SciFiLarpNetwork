using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Builds the Management application's Siren representations of registered devices and unused registration codes.
/// Write actions are advertised only when <paramref name="canWrite"/> is set; the server still authorizes and
/// validates every request. <paramref name="networks"/> holds every network, disabled ones included.
/// </summary>
internal sealed class DeviceAdministrationResources(
    IApplicationText text,
    string pathBase,
    bool canWrite,
    IReadOnlyList<NetworkSummary> networks)
{
    private const string JsonType = "application/json";

    public string DevicesPath => $"{pathBase}/api/v1/devices";

    public string CodesPath => $"{DevicesPath}/registration-codes";

    public SirenEntity<DeviceCollectionProperties> DeviceCollection(IReadOnlyList<RegisteredDevice> devices)
    {
        var enabled = networks.Where(network => network.IsEnabled).ToArray();
        return new SirenEntity<DeviceCollectionProperties>
        {
            Class = ["device-collection"],
            Properties = new DeviceCollectionProperties(
                text.GetLocalizedText("api.devices"),
                enabled.FirstOrDefault(network => network.IsDefault)?.Name,
                [.. DeviceResources.InScreenOrder(enabled).Select(DeviceResources.Properties)]),
            Entities = [.. devices.Select(DeviceEntity)],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = DevicesPath },
                new SirenLink { Rel = [SirenRelations.RegistrationCodes], Href = CodesPath }
            ]
        };
    }

    public SirenEntity<RegistrationCodeCollectionProperties> CodeCollection(IReadOnlyList<RegistrationCodeSummary> codes) =>
        new()
        {
            Class = ["registration-code-collection"],
            Properties = new RegistrationCodeCollectionProperties(text.GetLocalizedText("api.registrationCodes")),
            Entities = [.. codes.Select(CodeEntity)],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = CodesPath },
                new SirenLink { Rel = [SirenRelations.Devices], Href = DevicesPath }
            ],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "issue-registration-code",
                        Href = CodesPath,
                        Method = "POST",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.issueRegistrationCode"),
                        Fields = [NetworksField()]
                    }
                ]
                : null
        };

    public SirenEntity<IssuedRegistrationCodeProperties> IssuedCode(RegistrationCodeIssue issue) =>
        new()
        {
            Class = ["registration-code"],
            Properties = new IssuedRegistrationCodeProperties(
                issue.CodeId,
                issue.Code,
                issue.ExpiresAtUtc,
                ListedNetworks(issue.NetworkIds)),
            Links = [new SirenLink { Rel = ["collection"], Href = CodesPath }]
        };

    private SirenSubEntity DeviceEntity(RegisteredDevice device)
    {
        var path = $"{DevicesPath}/{device.DeviceId:D}";
        return new SirenSubEntity
        {
            Rel = ["item"],
            Class = ["device"],
            Properties = SirenJson.ToElement(new RegisteredDeviceProperties(
                device.DeviceId,
                device.Name,
                device.RegisteredAtUtc,
                device.RegisteredBy,
                device.Version,
                ListedNetworks(device.NetworkIds))),
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "change-device-networks",
                        Href = $"{path}/networks",
                        Method = "PUT",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.changeDeviceNetworks"),
                        Fields =
                        [
                            new SirenField
                            {
                                Name = "version",
                                Type = "hidden",
                                Value = SirenJson.ToElement(device.Version),
                                Title = text.GetLocalizedText("skills.version")
                            },
                            NetworksField()
                        ]
                    },
                    new SirenAction
                    {
                        Name = "unregister-device",
                        Href = path,
                        Method = "DELETE",
                        Title = text.GetLocalizedText("api.unregisterDevice")
                    }
                ]
                : null
        };
    }

    private SirenSubEntity CodeEntity(RegistrationCodeSummary code) =>
        new()
        {
            Rel = ["item"],
            Class = ["registration-code"],
            Properties = SirenJson.ToElement(new RegistrationCodeProperties(
                code.CodeId,
                code.IssuedBy,
                code.IssuedAtUtc,
                code.ExpiresAtUtc,
                ListedNetworks(code.NetworkIds))),
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "cancel-registration-code",
                        Href = $"{CodesPath}/{code.CodeId:D}",
                        Method = "DELETE",
                        Title = text.GetLocalizedText("api.cancelRegistrationCode")
                    }
                ]
                : null
        };

    /// <summary>Default network first, then by name; a network no longer in the catalog is left out.</summary>
    private ListedNetworkProperties[] ListedNetworks(IReadOnlyList<Guid> networkIds) =>
    [
        .. DeviceResources.InScreenOrder(networks.Where(network => networkIds.Contains(network.NetworkId)))
            .Select(network => new ListedNetworkProperties(network.NetworkId, network.Name, network.Theme, network.IsEnabled))
    ];

    private SirenField NetworksField() =>
        new() { Name = "networkIds", Type = "hidden", Title = text.GetLocalizedText("deviceRegistration.networks") };
}
