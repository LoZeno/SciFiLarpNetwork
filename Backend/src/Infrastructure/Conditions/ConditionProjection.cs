using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions;

public partial class ConditionProjection : SingleStreamProjection<ConditionDocument, Guid>
{
    public ConditionProjection()
    {
        IncludeType<ConditionCreated>();
        IncludeType<ConditionDetailsChanged>();
        IncludeType<ConditionArchived>();
        IncludeType<ConditionUnarchived>();
    }

    public override ConditionDocument? Evolve(ConditionDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            ConditionCreated created => new ConditionDocument(
                created.ConditionId,
                created.Name,
                created.NormalizedName,
                created.Description,
                IsArchived: false),
            ConditionDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                Description = changed.Description
            },
            ConditionArchived when snapshot is not null => snapshot with { IsArchived = true },
            ConditionUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };
}
