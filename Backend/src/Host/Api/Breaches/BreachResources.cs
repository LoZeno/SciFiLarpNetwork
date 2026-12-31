using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Builds the Siren representations of a hacking session and of a breached network (SPEC-68).</summary>
internal sealed class BreachResources(IApplicationText text, string pathBase)
{
    private readonly BreachActions actions = new(text);

    private readonly DeviceResources device = new(text, pathBase);

    private string SessionPath => device.HackingSessionPath;

    private string BreachPath => $"{device.DevicePath}/breach";

    /// <summary>
    /// Every remote breach has the same address, so the image's id in the query makes the browser load the image of another
    /// network. The endpoint does not read it.
    /// </summary>
    private string BackgroundImagePath(NetworkSummary network) =>
        $"{BreachPath}/background-image?image={network.BackgroundImage?.ImageId:N}";

    /// <returns>The session. The device of a remote breach may not open the network, so its look comes with it instead of a
    /// link.</returns>
    public SirenEntity<HackingSessionProperties> Session(HackingSession session, NetworkSummary network, bool showsLevel) =>
        new()
        {
            Class = ["hacking-session"],
            Properties = new HackingSessionProperties(session.SessionId, network.NetworkId, network.Code,
                session.BreachId is not null, session.IsRemote, session.ExpiresAtUtc,
                showsLevel ? network.ProtectionLevel : null),
            Entities = session.IsRemote ? [DeviceResources.RemoteNetwork(network, BackgroundImagePath(network))] : null,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = SessionPath },
                .. session.IsRemote
                    ? Array.Empty<SirenLink>()
                    : [new SirenLink { Rel = [SirenRelations.Network], Href = device.NetworkPath(network.NetworkId) }],
                new SirenLink { Rel = [SirenRelations.Device], Href = device.DevicePath },
                new SirenLink
                {
                    Rel = [SirenRelations.HackingChallenges],
                    Href = $"{pathBase}{HackingChallengesController.Route}"
                },
                .. session.BreachId is null
                    ? Array.Empty<SirenLink>()
                    : [new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath }]
            ],
            Actions = [Leave(session)]
        };

    public SirenEntity<BreachProperties> Breach(HackingSession session, NetworkSummary network, BreachDatapad? datapad) =>
        new()
        {
            Class = ["breach"],
            Properties = new BreachProperties(network.NetworkId, network.Code, datapad?.Name),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = BreachPath },
                new SirenLink { Rel = [SirenRelations.HackingSession], Href = SessionPath },
                new SirenLink { Rel = [SirenRelations.BreachNews], Href = $"{BreachPath}/news" },
                new SirenLink { Rel = [SirenRelations.BreachNodes], Href = $"{BreachPath}/nodes" },
                new SirenLink { Rel = [SirenRelations.MediaContent], Href = $"{BreachPath}/media/{{mediaId}}/content" }
            ],
            Actions =
            [
                actions.Post("choose-datapad", $"{BreachPath}/datapad", "breach.chooseDatapad",
                    new SirenField { Name = "accessCode", Type = "text", Title = text.GetLocalizedText("breach.datapadCode") }),
                actions.Post("copy-to-datapad", $"{BreachPath}/copies", "breach.copyToDatapad",
                    new SirenField { Name = "requestId", Type = "hidden" },
                    new SirenField { Name = "source", Type = "hidden" },
                    new SirenField { Name = "sourceId", Type = "hidden" },
                    new SirenField { Name = "attachmentId", Type = "hidden" }),
                Leave(session)
            ]
        };

    public SirenEntity<BreachCopyProperties> Copy(BreachDatapad datapad) =>
        new()
        {
            Class = ["breach-copy"],
            Properties = new BreachCopyProperties(datapad.Name),
            Links = [new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath }]
        };

    /// <summary>Leaving a remote breach does not sign the hacker out.</summary>
    private SirenAction Leave(HackingSession session) =>
        new()
        {
            Name = "leave",
            Href = session.IsRemote ? $"{pathBase}{RemoteBreachController.Route}" : SessionPath,
            Method = "DELETE",
            Type = "application/json",
            Title = text.GetLocalizedText("breach.leave")
        };
}
