using SciFiLarpNetwork.Backend.Api.ItemIdentification;
using SciFiLarpNetwork.Backend.Api.SubstanceIdentification;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>Builds the Siren representations of one workbench for players (WEBFORM-23).</summary>
internal sealed class WorkbenchResources(IApplicationText text, string pathBase, WorkbenchRoute bench)
{
    private const string JsonType = "application/json";

    private string ScreenPath => $"{pathBase}{bench.Path}";

    public string AttemptPath(Guid attemptId) => $"{ScreenPath}/attempts/{attemptId:D}";

    public SirenEntity<WorkbenchScreenProperties> Screen(bool failureUsesUpCards) =>
        new()
        {
            Class = ["workbench-screen"],
            Properties = new WorkbenchScreenProperties(
                text.GetLocalizedText(bench.TitleKey), failureUsesUpCards, WorkbenchRules.MaximumCards),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ScreenPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" },
                new SirenLink
                {
                    Rel = [SirenRelations.CharacterProducts],
                    Href = $"{pathBase}{CharacterProductResources.Route}",
                    Title = text.GetLocalizedText("workbenches.myProducts")
                }
            ],
            Actions =
            [
                Action("read-card", $"{ScreenPath}/cards", "POST", "workbenches.addCard",
                    Field("code", "text", "cardIdentification.code"), Field("benchCardIds", "hidden")),
                Action("start-attempt", $"{ScreenPath}/attempts", "POST", "workbenches.make",
                    Field("requestId", "hidden"), Field("cardIds", "hidden"), Field("sawFailureWarning", "hidden")),
                Action("close-start", $"{ScreenPath}/closed-requests", "POST", "workbenches.stop",
                    Field("requestId", "hidden"))
            ]
        };

    /// <summary>A read card is not kept, so it has no address of its own.</summary>
    public SirenEntity<WorkbenchCard> Card(WorkbenchCard card) =>
        new() { Class = ["workbench-card"], Properties = card, Links = [ScreenLink()] };

    public SirenEntity<WorkbenchAttemptProperties> Attempt(WorkbenchAttempt attempt) =>
        new()
        {
            Class = ["workbench-attempt"],
            Properties = new WorkbenchAttemptProperties(
                attempt.AttemptId,
                attempt.StartedAtUtc,
                attempt.SecondsLeft,
                attempt.Result?.Outcome,
                attempt.Result?.Product?.PickupCode),
            Entities = attempt.Result?.Product is { } product ? [Made(product)] : null,
            Links = [ScreenLink()],
            Actions = attempt.Result is null
                ?
                [
                    Action("get-result", $"{AttemptPath(attempt.AttemptId)}/result", "POST", "workbenches.make"),
                    Action("cancel-attempt", AttemptPath(attempt.AttemptId), "DELETE", "workbenches.stop")
                ]
                : null
        };

    /// <param name="attemptId">The attempt the closed request had started, which the client can then cancel.</param>
    public SirenEntity<ClosedWorkbenchStartProperties> ClosedStart(Guid? attemptId) =>
        new()
        {
            Class = ["closed-workbench-start"],
            Properties = new ClosedWorkbenchStartProperties(attemptId is not null, attemptId),
            Links = [ScreenLink()],
            Actions = attemptId is { } id ? [Action("cancel-attempt", AttemptPath(id), "DELETE", "workbenches.stop")] : null
        };

    private SirenSubEntity Made(MadeProduct product) =>
        product switch
        {
            { Item: { } item } => Made(item),
            { Substance: { } substance } => Made(substance),
            _ => throw new InvalidOperationException("A made product is an item or a substance.")
        };

    private SirenSubEntity Made(IdentifiedItem item) =>
        new()
        {
            Rel = [SirenRelations.MadeItem],
            Class = ["identified-item"],
            Properties = SirenJson.ToElement(IdentifiedItemProperties.Of(item)),
            Links = [.. ItemIdentificationResources.ImageLinks(item.ImageId, pathBase)]
        };

    private SirenSubEntity Made(IdentifiedSubstance substance) =>
        new()
        {
            Rel = [SirenRelations.MadeSubstance],
            Class = ["identified-substance"],
            Properties = SirenJson.ToElement(IdentifiedSubstanceProperties.Of(substance)),
            Links = [.. SubstanceIdentificationResources.ImageLinks(substance.ImageId, pathBase)]
        };

    private SirenLink ScreenLink() => new() { Rel = [bench.Relation], Href = ScreenPath };

    private SirenAction Action(string name, string href, string method, string titleKey, params SirenField[] fields) =>
        new()
        {
            Name = name,
            Href = href,
            Method = method,
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };

    private SirenField Field(string name, string type, string? titleKey = null) =>
        new() { Name = name, Type = type, Title = titleKey is null ? null : text.GetLocalizedText(titleKey) };
}
