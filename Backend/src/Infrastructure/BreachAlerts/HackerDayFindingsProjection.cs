using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

public partial class HackerDayFindingsProjection : SingleStreamProjection<HackerDayFindingsDocument, Guid>
{
    public HackerDayFindingsProjection()
    {
        IncludeType<HackedThingFound>();
        IncludeType<HackOriginFound>();
    }

    public override HackerDayFindingsDocument? Evolve(HackerDayFindingsDocument? snapshot, Guid id, IEvent e)
    {
        var findings = snapshot ?? new HackerDayFindingsDocument(id);
        return e.Data switch
        {
            HackedThingFound found => findings with
            {
                Things = [.. findings.Things, new FoundThing(found.AlertId, found.Finding, found.OccurredAtUtc)]
            },
            HackOriginFound found => findings with
            {
                Origins = [.. findings.Origins, new FoundOrigin(found.AlertId, found.DeviceName, found.OccurredAtUtc)]
            },
            _ => snapshot
        };
    }
}
