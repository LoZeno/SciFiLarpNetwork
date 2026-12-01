using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

public partial class SubstancePrintProjection : SingleStreamProjection<SubstancePrintDocument, Guid>
{
    public SubstancePrintProjection()
    {
        IncludeType<SubstancePrintCreated>();
    }

    public override SubstancePrintDocument? Evolve(SubstancePrintDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            SubstancePrintCreated created => new SubstancePrintDocument(
                created.PrintId, [.. created.SubstanceIds], created.CopiesPerSubstance, [.. created.CopyIds]),
            _ => snapshot
        };
}
