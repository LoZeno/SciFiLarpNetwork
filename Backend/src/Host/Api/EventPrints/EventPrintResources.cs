using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Domain.LarpEvents;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

/// <summary>
/// Builds the Siren representation of an event's print list. A preview saves nothing, so readers get it. Printing makes
/// copies, so it is offered only when <paramref name="canWrite"/> is set; changing the list also needs an Open event.
/// The server still authorizes and validates every request.
/// </summary>
internal sealed class EventPrintResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    public string PrintListPath(Guid eventId) => $"{pathBase}/api/v1/events/{eventId:D}/print-list";

    public SirenEntity<EventPrintListSummary> PrintList(EventPrintListSummary list)
    {
        var path = PrintListPath(list.EventId);
        return new SirenEntity<EventPrintListSummary>
        {
            Class = ["event-print-list"],
            Properties = list,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = path },
                new SirenLink { Rel = [SirenRelations.Event], Href = $"{pathBase}/api/v1/events/{list.EventId:D}" },
                new SirenLink { Rel = [SirenRelations.Items], Href = $"{pathBase}/api/v1/items" },
                new SirenLink { Rel = [SirenRelations.Substances], Href = $"{pathBase}/api/v1/substances" },
                new SirenLink { Rel = [SirenRelations.Datapads], Href = $"{pathBase}/api/v1/datapads" }
            ],
            Actions = [PartAction("preview-event-print", $"{path}/preview", "api.previewEventPrint", withRun: false), .. WriteActions(list, path)]
        };
    }

    private SirenAction[] WriteActions(EventPrintListSummary list, string path)
    {
        if (!canWrite)
        {
            return [];
        }

        var print = PartAction("print-event-print", $"{path}/print", "api.printEventPrint", withRun: true);
        return list.EventStatus == LarpEventStatus.Open
            ?
            [
                print,
                new SirenAction
                {
                    Name = "set-print-entry",
                    Href = path,
                    Method = "POST",
                    Type = JsonType,
                    Title = text.GetLocalizedText("api.setPrintEntry"),
                    Fields =
                    [
                        Field("kind", "text", "eventPrints.kind", (CopySubjectKind?)null),
                        Field("subjectId", "hidden", "eventPrints.subject", (Guid?)null),
                        Field("copies", "number", "eventPrints.copies", (int?)null)
                    ]
                },
                new SirenAction
                {
                    Name = "remove-print-entry",
                    Href = $"{path}/remove",
                    Method = "POST",
                    Type = JsonType,
                    Title = text.GetLocalizedText("api.removePrintEntry"),
                    Fields =
                    [
                        Field("kind", "text", "eventPrints.kind", (CopySubjectKind?)null),
                        Field("subjectId", "hidden", "eventPrints.subject", (Guid?)null)
                    ]
                }
            ]
            : [print];
    }

    private SirenAction PartAction(string name, string href, string titleKey, bool withRun) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields =
            [
                Field("group", "text", "eventPrints.group", (EventPrintGroup?)null),
                Field("part", "number", "eventPrints.part", (int?)1),
                Field("fingerprint", "hidden", "eventPrints.fingerprint", (string?)null),
                .. withRun ? [Field("runId", "hidden", "eventPrints.run", (Guid?)null)] : Array.Empty<SirenField>()
            ]
        };

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
