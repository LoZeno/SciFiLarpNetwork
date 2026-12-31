using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.BreachAlerts;

/// <summary>Builds the Siren representation of a character's breach alerts (SPEC-70).</summary>
internal sealed class BreachAlertResources(IApplicationText text, string pathBase)
{
    private const string Route = "/api/v1/device/breach-alerts";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.BreachAlerts, Route, "breachAlerts.title", [GameFlag.AccessCybersecurity]);

    private string AlertsPath => $"{pathBase}{Route}";

    public SirenEntity<BreachAlertsProperties> Alerts(IReadOnlyList<BreachAlert> alerts) =>
        new()
        {
            Class = ["breach-alerts", "collection"],
            Properties = new BreachAlertsProperties(alerts.Count(alert => alert.IsNew)),
            Entities =
            [
                .. alerts.Select(alert => new SirenSubEntity
                {
                    Rel = [SirenRelations.BreachAlert],
                    Class = ["breach-alert"],
                    Properties = SirenJson.ToElement(Properties(alert))
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = AlertsPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = "mark-breach-alerts-seen",
                    Href = $"{AlertsPath}/seen",
                    Method = "POST",
                    Type = "application/json",
                    Title = text.GetLocalizedText("breachAlerts.markSeen"),
                    Fields = [new SirenField { Name = "alertIds", Type = "hidden" }]
                }
            ]
        };

    private static BreachAlertProperties Properties(BreachAlert alert) =>
        new(alert.AlertId,
            alert.OriginTargetId,
            alert.TerminalName,
            alert.RaisedAtUtc,
            alert.IsNew,
            alert.CooldownLeft is { } wait ? (int)Math.Ceiling(wait.TotalSeconds) : null,
            alert.Origin,
            [
                .. alert.Findings.Select(finding => new BreachFindingProperties(finding.Target, finding.NodeLabel, finding.Name,
                    [.. finding.Actions.Select(done => new BreachFindingActionProperties(done.Action, done.LastAtUtc))],
                    finding.FoundAtUtc))
            ]);
}
