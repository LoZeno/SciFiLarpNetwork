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
    private const string JsonType = "application/json";

    private readonly DeviceResources device = new(text, pathBase);

    private string SessionPath => device.HackingSessionPath;

    private string BreachPath => $"{device.DevicePath}/breach";

    public SirenEntity<HackingSessionProperties> Session(HackingSession session, NetworkSummary network, bool showsLevel) =>
        new()
        {
            Class = ["hacking-session"],
            Properties = new HackingSessionProperties(session.SessionId, network.NetworkId, network.Code,
                session.BreachId is not null, session.ExpiresAtUtc, showsLevel ? network.ProtectionLevel : null),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = SessionPath },
                new SirenLink { Rel = [SirenRelations.Network], Href = device.NetworkPath(network.NetworkId) },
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
            Actions = [Leave()]
        };

    public SirenEntity<BreachProperties> Breach(NetworkSummary network, BreachDatapad? datapad) =>
        new()
        {
            Class = ["breach"],
            Properties = new BreachProperties(network.NetworkId, network.Code, datapad?.Name),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = BreachPath },
                new SirenLink { Rel = [SirenRelations.HackingSession], Href = SessionPath },
                new SirenLink { Rel = [SirenRelations.BreachNodes], Href = $"{BreachPath}/nodes" },
                new SirenLink { Rel = [SirenRelations.MediaContent], Href = $"{BreachPath}/media/{{mediaId}}/content" }
            ],
            Actions =
            [
                Post("choose-datapad", $"{BreachPath}/datapad", "breach.chooseDatapad",
                    new SirenField { Name = "accessCode", Type = "text", Title = text.GetLocalizedText("breach.datapadCode") }),
                Post("copy-to-datapad", $"{BreachPath}/copies", "breach.copyToDatapad",
                    new SirenField { Name = "requestId", Type = "hidden" },
                    new SirenField { Name = "source", Type = "hidden" },
                    new SirenField { Name = "sourceId", Type = "hidden" }),
                Leave()
            ]
        };

    public SirenEntity<BreachCopyProperties> Copy(BreachDatapad datapad) =>
        new()
        {
            Class = ["breach-copy"],
            Properties = new BreachCopyProperties(datapad.Name),
            Links = [new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath }]
        };

    private SirenAction Leave() =>
        new()
        {
            Name = "leave",
            Href = SessionPath,
            Method = "DELETE",
            Type = JsonType,
            Title = text.GetLocalizedText("breach.leave")
        };

    private SirenAction Post(string name, string href, string titleKey, params IReadOnlyList<SirenField> fields) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };
}
