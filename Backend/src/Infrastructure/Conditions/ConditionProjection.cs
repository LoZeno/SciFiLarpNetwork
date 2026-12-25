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
        IncludeType<ConditionSampleCodeAdded>();
        IncludeType<ConditionSampleCodeRemoved>();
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
            ConditionSampleCodeAdded added when snapshot is not null => snapshot with
            {
                SampleCodes = [.. snapshot.SampleCodes.Append(added.SampleCode).Order(StringComparer.Ordinal)]
            },
            ConditionSampleCodeRemoved removed when snapshot is not null => snapshot with
            {
                SampleCodes = [.. snapshot.SampleCodes.Where(code => code != removed.SampleCode)]
            },
            ConditionArchived when snapshot is not null => snapshot with { IsArchived = true },
            ConditionUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };
}
