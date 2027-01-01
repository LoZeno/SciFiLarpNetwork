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

    public string CharacterSessionPath => $"{DevicePath}/character-session";

    public string HackingSessionPath => $"{DevicePath}/hacking-session";

    private SirenLink CharacterSessionLink => new() { Rel = [SirenRelations.CharacterSession], Href = CharacterSessionPath };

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
                new SirenLink { Rel = ["up"], Href = $"{pathBase}/api/v1" },
                CharacterSessionLink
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
                CharacterSessionLink,
                new SirenLink { Rel = [SirenRelations.HackingSession], Href = HackingSessionPath },
                .. BackgroundImageLinks(network) ?? []
            ],
            Actions =
            [
                SignInAction(network.NetworkId),
                EndCharacterSessionAction(),
                CreateCredentialsAction(network.NetworkId),
                HackingAccessAction(network.NetworkId)
            ]
        };

    /// <summary>
    /// Ends every session of this device; the sign-in screen sends it when it opens, and a signed-in
    /// character's pages when the character signs out (WEBFORM-26).
    /// </summary>
    public SirenAction EndCharacterSessionAction() =>
        new()
        {
            Name = "end-character-session",
            Href = CharacterSessionPath,
            Method = "DELETE",
            Type = JsonType,
            Title = text.GetLocalizedText("networkSignIn.endSession")
        };

    /// <summary>Signs a character in with its access code (SPEC-43), or its username and password (SPEC-45).</summary>
    private SirenAction SignInAction(Guid networkId) =>
        new()
        {
            Name = "sign-in",
            Href = $"{NetworkPath(networkId)}/sign-in",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("networkSignIn.signIn"),
            Fields = CredentialFields()
        };

    /// <summary>Creates or replaces a character's username and password with its access code (SPEC-45).</summary>
    private SirenAction CreateCredentialsAction(Guid networkId) =>
        new()
        {
            Name = "create-credentials",
            Href = $"{NetworkPath(networkId)}/credentials",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("networkSignIn.createCredentials"),
            Fields = CredentialFields()
        };

    /// <summary>Lets a hacker in to the network's hacking access, with the same proofs as a sign-in (SPEC-68).</summary>
    private SirenAction HackingAccessAction(Guid networkId) =>
        new()
        {
            Name = "hacking-access",
            Href = $"{NetworkPath(networkId)}/hacking-access",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("networkSignIn.hackingAccess"),
            Fields = CredentialFields()
        };

    private SirenField[] CredentialFields() =>
    [
        new SirenField { Name = "accessCode", Type = "text", Title = text.GetLocalizedText("networkSignIn.accessCode") },
        new SirenField { Name = "userName", Type = "text", Title = text.GetLocalizedText("networkSignIn.userName") },
        new SirenField { Name = "password", Type = "password", Title = text.GetLocalizedText("networkSignIn.password") }
    ];

    /// <summary>The look of a network that the device itself may not open (SPEC-50).</summary>
    /// <param name="backgroundImagePath">Where the player who was let in to the network gets its image.</param>
    public static SirenSubEntity RemoteNetwork(NetworkSummary network, string backgroundImagePath) =>
        new()
        {
            Rel = [SirenRelations.Network],
            Class = ["device-network"],
            Properties = SirenJson.ToElement(Properties(network)),
            Links = BackgroundImageLinks(network, backgroundImagePath)
        };

    private SirenLink[]? BackgroundImageLinks(NetworkSummary network) =>
        BackgroundImageLinks(network, $"{NetworkPath(network.NetworkId)}/background-image");

    private static SirenLink[]? BackgroundImageLinks(NetworkSummary network, string path) =>
        network.BackgroundImage is { } image
            ? [new SirenLink { Rel = [SirenRelations.BackgroundImage], Href = path, Type = image.MediaType }]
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
