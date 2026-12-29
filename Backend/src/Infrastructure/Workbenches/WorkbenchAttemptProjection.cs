using JasperFx.Events;
using Marten.Events.Projections;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>Splits a character's one stream of attempts into a document for each attempt.</summary>
public partial class WorkbenchAttemptProjection : MultiStreamProjection<WorkbenchAttemptDocument, Guid>
{
    public WorkbenchAttemptProjection()
    {
        Identity<WorkbenchAttemptStarted>(started => started.AttemptId);
        Identity<WorkbenchAttemptCancelled>(cancelled => cancelled.AttemptId);
        Identity<WorkbenchAttemptCompleted>(completed => completed.AttemptId);
    }

    public override WorkbenchAttemptDocument? Evolve(WorkbenchAttemptDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            WorkbenchAttemptStarted started when snapshot is null => New(started),
            WorkbenchAttemptCancelled when snapshot is not null => snapshot with { IsCancelled = true },
            WorkbenchAttemptCompleted completed when snapshot is not null => snapshot with
            {
                Outcome = completed.Outcome,
                CardIdsUsedUpElsewhere = completed.CardIdsUsedUpElsewhere,
                ProductId = completed.ProductId
            },
            _ => snapshot
        };

    private static WorkbenchAttemptDocument New(WorkbenchAttemptStarted started)
    {
        var readyAt = started.OccurredAtUtc.AddSeconds(started.WaitSeconds);
        return new WorkbenchAttemptDocument(
            started.AttemptId,
            started.CharacterId,
            started.Workbench,
            started.CardIds,
            started.Match,
            started.ProductKind,
            started.ProductSubjectId,
            started.MakesEmptyDatapad,
            started.FailureUsesUpInputs,
            started.OccurredAtUtc,
            readyAt,
            readyAt + WorkbenchRules.ResultWindow,
            IsCancelled: false,
            Outcome: null,
            CardIdsUsedUpElsewhere: [],
            ProductId: null);
    }
}
