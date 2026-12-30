using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

public partial class BreachProjection : SingleStreamProjection<BreachDocument, Guid>
{
    public BreachProjection()
    {
        IncludeType<BreachStarted>();
        IncludeType<BreachEnded>();
        IncludeType<BreachDatapadChosen>();
        IncludeType<BreachNodeOpened>();
    }

    public override BreachDocument? Evolve(BreachDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            BreachStarted started => new BreachDocument(id, started.BreachId, started.CharacterId, started.NetworkId,
                started.NetworkName, started.DeviceId, started.SessionId, started.OccurredAtUtc),
            BreachEnded ended when snapshot is not null => snapshot with { EndedAtUtc = ended.OccurredAtUtc },
            BreachDatapadChosen chosen when snapshot is not null => snapshot with
            {
                CopyDatapad = new DatapadKey(chosen.DatapadId, chosen.AccessCode, chosen.CopyId)
            },
            BreachNodeOpened opened when snapshot is not null => snapshot with
            {
                OpenedNodes =
                [
                    .. snapshot.OpenedNodes.Where(node => node.NodeId != opened.NodeId),
                    new OpenedBreachNode(opened.NodeId, opened.LevelRaisedVersion)
                ]
            },
            _ => snapshot
        };
}
