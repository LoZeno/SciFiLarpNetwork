using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

public partial class WorkbenchProductProjection : SingleStreamProjection<WorkbenchProductDocument, Guid>
{
    public WorkbenchProductProjection()
    {
        IncludeType<WorkbenchProductMade>();
        IncludeType<WorkbenchProductPrinted>();
        IncludeType<WorkbenchProductHandedOver>();
        IncludeType<WorkbenchProductCancelled>();
    }

    public override WorkbenchProductDocument? Evolve(WorkbenchProductDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            WorkbenchProductMade made => new WorkbenchProductDocument(
                made.ProductId,
                made.CharacterId,
                made.Workbench,
                made.SubjectKind,
                made.SubjectId,
                made.MakesEmptyDatapad,
                made.PickupCode,
                OpenPickupCode: made.PickupCode,
                WorkbenchProductState.Waiting,
                CopyId: null,
                DatapadId: null,
                made.OccurredAtUtc),
            WorkbenchProductPrinted printed when snapshot is not null => snapshot with
            {
                State = WorkbenchProductState.Printed,
                CopyId = printed.CopyId,
                DatapadId = printed.DatapadId
            },
            WorkbenchProductHandedOver when snapshot is not null => snapshot with
            {
                State = WorkbenchProductState.HandedOver,
                OpenPickupCode = null
            },
            WorkbenchProductCancelled when snapshot is not null => snapshot with
            {
                State = WorkbenchProductState.Cancelled,
                OpenPickupCode = null
            },
            _ => snapshot
        };
}
