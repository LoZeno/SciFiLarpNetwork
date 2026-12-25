using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

public partial class WorkbenchBenchProjection : SingleStreamProjection<WorkbenchBenchDocument, Guid>
{
    public WorkbenchBenchProjection()
    {
        IncludeType<WorkbenchAttemptStarted>();
    }

    public override WorkbenchBenchDocument? Evolve(WorkbenchBenchDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            WorkbenchAttemptStarted started => new WorkbenchBenchDocument(
                id,
                started.AttemptId,
                CharacterStartLimit.Append(snapshot?.RecentStarts ?? [], started.OccurredAtUtc)),
            _ => snapshot
        };
}
