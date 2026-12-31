using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

public partial class BreachAlertProjection : SingleStreamProjection<BreachAlertDocument, Guid>
{
    public BreachAlertProjection()
    {
        IncludeType<BreachAlertRaised>();
        IncludeType<BreachAlertSeen>();
    }

    public override BreachAlertDocument? Evolve(BreachAlertDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            BreachAlertRaised raised => new BreachAlertDocument(id, raised.DefenderId, raised.BreachId, raised.HackerId,
                raised.HackerName, raised.NetworkId, raised.EventId, raised.GameDay,
                BreachAlertIds.HackerDay(raised.HackerId, raised.NetworkId, raised.GameDay),
                raised.IsRemote ? BreachAlertIds.OriginTarget(id) : null, raised.DeviceId, raised.DeviceName,
                raised.OccurredAtUtc),
            BreachAlertSeen when snapshot is not null => snapshot with { IsSeen = true },
            _ => snapshot
        };
}
