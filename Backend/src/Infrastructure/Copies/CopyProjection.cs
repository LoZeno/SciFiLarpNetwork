using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

public partial class CopyProjection : SingleStreamProjection<CopyDocument, Guid>
{
    public CopyProjection()
    {
        IncludeType<CopyPrinted>();
        IncludeType<CopyDeactivated>();
        IncludeType<CopyReactivated>();
    }

    public override CopyDocument? Evolve(CopyDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            CopyPrinted printed => new CopyDocument(
                printed.CopyId,
                printed.Kind,
                printed.SubjectId,
                printed.PrintId,
                printed.OccurredAtUtc,
                e.UserName,
                IsActive: true,
                ChangedAtUtc: null,
                ChangedBy: null),
            CopyDeactivated deactivated when snapshot is not null => snapshot with
            {
                IsActive = false,
                ChangedAtUtc = deactivated.OccurredAtUtc,
                ChangedBy = e.UserName
            },
            CopyReactivated reactivated when snapshot is not null => snapshot with
            {
                IsActive = true,
                ChangedAtUtc = reactivated.OccurredAtUtc,
                ChangedBy = e.UserName
            },
            _ => snapshot
        };
}
