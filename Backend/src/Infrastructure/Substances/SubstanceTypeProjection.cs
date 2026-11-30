using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

public partial class SubstanceTypeProjection : SingleStreamProjection<SubstanceTypeDocument, Guid>
{
    public SubstanceTypeProjection()
    {
        IncludeType<SubstanceTypeCreated>();
        IncludeType<SubstanceTypeRenamed>();
        IncludeType<SubstanceTypeArchived>();
        IncludeType<SubstanceTypeUnarchived>();
    }

    public override SubstanceTypeDocument? Evolve(SubstanceTypeDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            SubstanceTypeCreated created => new SubstanceTypeDocument(
                created.SubstanceTypeId, created.Name, created.NormalizedName, created.Role, IsArchived: false),
            SubstanceTypeRenamed renamed when snapshot is not null => snapshot with
            {
                Name = renamed.Name,
                NormalizedName = renamed.NormalizedName
            },
            SubstanceTypeArchived when snapshot is not null => snapshot with { IsArchived = true },
            SubstanceTypeUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };
}
