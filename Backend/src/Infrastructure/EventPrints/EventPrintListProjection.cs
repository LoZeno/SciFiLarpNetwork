using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.EventPrintListEvents;
using SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints;

public partial class EventPrintListProjection : SingleStreamProjection<EventPrintListDocument, Guid>
{
    public EventPrintListProjection()
    {
        IncludeType<EventPrintEntrySet>();
        IncludeType<EventPrintEntryRemoved>();
    }

    public override EventPrintListDocument? Evolve(EventPrintListDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            EventPrintEntrySet set => (snapshot ?? new EventPrintListDocument(set.PrintListId, set.LarpEventId, [])) with
            {
                Entries =
                [
                    .. Others(snapshot, set.Kind, set.SubjectId),
                    new EventPrintListEntry(set.Kind, set.SubjectId, set.Copies)
                ]
            },
            EventPrintEntryRemoved removed when snapshot is not null => snapshot with
            {
                Entries = [.. Others(snapshot, removed.Kind, removed.SubjectId)]
            },
            _ => snapshot
        };

    private static IEnumerable<EventPrintListEntry> Others(EventPrintListDocument? list, Domain.Copies.CopySubjectKind kind,
        Guid subjectId) =>
        list?.Entries.Where(entry => entry.Kind != kind || entry.SubjectId != subjectId) ?? [];
}
