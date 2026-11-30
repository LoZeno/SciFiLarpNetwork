using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

public partial class SubstanceCopyProjection : SingleStreamProjection<SubstanceCopyDocument, Guid>
{
    public SubstanceCopyProjection()
    {
        IncludeType<SubstanceCopyPrinted>();
        IncludeType<SubstanceCopyDeactivated>();
        IncludeType<SubstanceCopyReactivated>();
    }

    public override SubstanceCopyDocument? Evolve(SubstanceCopyDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            SubstanceCopyPrinted printed => new SubstanceCopyDocument(
                printed.CopyId,
                printed.SubstanceId,
                printed.PrintId,
                printed.OccurredAtUtc,
                e.UserName,
                IsActive: true,
                ChangedAtUtc: null,
                ChangedBy: null),
            SubstanceCopyDeactivated deactivated when snapshot is not null => snapshot with
            {
                IsActive = false,
                ChangedAtUtc = deactivated.OccurredAtUtc,
                ChangedBy = e.UserName
            },
            SubstanceCopyReactivated reactivated when snapshot is not null => snapshot with
            {
                IsActive = true,
                ChangedAtUtc = reactivated.OccurredAtUtc,
                ChangedBy = e.UserName
            },
            _ => snapshot
        };
}
