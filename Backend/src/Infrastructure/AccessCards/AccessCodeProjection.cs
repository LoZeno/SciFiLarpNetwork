using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.AccessCodeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards;

public partial class AccessCodeProjection : SingleStreamProjection<AccessCodeDocument, Guid>
{
    public AccessCodeProjection()
    {
        IncludeType<AccessCodeIssued>();
    }

    public override AccessCodeDocument? Evolve(AccessCodeDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            AccessCodeIssued issued => new AccessCodeDocument(id, issued.EventId, issued.CharacterId, e.UserName,
                issued.OccurredAtUtc),
            _ => snapshot
        };
}
