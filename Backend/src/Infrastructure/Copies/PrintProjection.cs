using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

public partial class PrintProjection : SingleStreamProjection<PrintDocument, Guid>
{
    public PrintProjection()
    {
        IncludeType<PrintCreated>();
    }

    public override PrintDocument? Evolve(PrintDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            PrintCreated created => new PrintDocument(
                created.PrintId,
                created.Kind,
                [.. created.SubjectIds],
                created.CopiesPerSubject,
                [.. created.CopyIds],
                created.SubjectCopies is { } copies ? [.. copies] : null,
                created.LarpEventId,
                created.ProductIds),
            _ => snapshot
        };
}
