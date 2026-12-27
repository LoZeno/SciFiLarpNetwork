using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <summary>Builds the Siren representations of the challenges a character plays (CROSSCUT-03).</summary>
internal sealed class HackingChallengeResources(IApplicationText text, string pathBase)
{
    private const string JsonType = "application/json";

    private string ChallengesPath => $"{pathBase}{HackingChallengesController.Route}";

    public string ChallengePath(Guid challengeId) => $"{ChallengesPath}/{challengeId:D}";

    public SirenEntity<HackingChallengesProperties> Challenges(HackingChallenge? running) =>
        new()
        {
            Class = ["hacking-challenges"],
            Properties = new HackingChallengesProperties(),
            Entities = running is null
                ? null
                :
                [
                    new SirenSubEntity
                    {
                        Rel = ["item"],
                        Class = ["hacking-challenge"],
                        Href = ChallengePath(running.ChallengeId),
                        Properties = SirenJson.ToElement(Properties(running))
                    }
                ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ChallengesPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions =
            [
                Action("start-hacking-challenge", ChallengesPath, "hacking.startChallenge",
                [
                    new SirenField { Name = "requestId", Type = "hidden" },
                    new SirenField { Name = "target", Type = "hidden" },
                    new SirenField { Name = "targetId", Type = "hidden" },
                    new SirenField { Name = "plugCode", Type = "text", Title = text.GetLocalizedText("hacking.plugCode") }
                ]),
                Action("close-start", $"{ChallengesPath}/closed-requests", "common.cancel",
                    [new SirenField { Name = "requestId", Type = "hidden" }])
            ]
        };

    public SirenEntity<HackingChallengeProperties> Challenge(HackingChallenge challenge) =>
        new()
        {
            Class = ["hacking-challenge"],
            Properties = Properties(challenge),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ChallengePath(challenge.ChallengeId) },
                new SirenLink { Rel = ["collection"], Href = ChallengesPath }
            ],
            Actions = challenge.Outcome == ChallengeOutcome.Running ? PlayActions(challenge.ChallengeId) : null
        };

    public SirenEntity<ClosedHackingChallengeStartProperties> ClosedStart(ChallengeStartClosure closure) =>
        new()
        {
            Class = ["closed-hacking-challenge-start"],
            Properties = new ClosedHackingChallengeStartProperties(closure.Succeeded, closure.ChallengeId),
            Links = closure.ChallengeId is { } challengeId
                ?
                [
                    new SirenLink { Rel = ["collection"], Href = ChallengesPath },
                    new SirenLink { Rel = ["item"], Href = ChallengePath(challengeId) }
                ]
                : [new SirenLink { Rel = ["collection"], Href = ChallengesPath }],
            Actions = closure.ChallengeId is { } startedId ? [GiveUp(startedId)] : null
        };

    private IReadOnlyList<SirenAction> PlayActions(Guid challengeId) =>
    [
        Action("send-keys", $"{ChallengePath(challengeId)}/keys", "hacking.sendKeys",
        [
            new SirenField { Name = "firstKey", Type = "number" },
            new SirenField { Name = "keys", Type = "text" },
            new SirenField { Name = "noneLeft", Type = "checkbox" }
        ]),
        GiveUp(challengeId)
    ];

    private SirenAction GiveUp(Guid challengeId) =>
        Action("give-up", $"{ChallengePath(challengeId)}/give-up", "hacking.giveUp");

    private SirenAction Action(string name, string href, string titleKey, IReadOnlyList<SirenField>? fields = null) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };

    private static HackingChallengeProperties Properties(HackingChallenge challenge) =>
        new(challenge.ChallengeId, challenge.Target, challenge.TargetId, challenge.SecondsLeft, challenge.RequiredHits,
            challenge.Hits, challenge.NextKey, challenge.MaxKeystrokesPerSecond, challenge.Outcome,
            challenge.CooldownLeft is { } wait ? (int)Math.Ceiling(wait.TotalSeconds) : null);
}
