using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.MedicalAnalysisEvents;
using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses.MedicalAnalysisDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses;

public partial class MedicalAnalysisProjection : SingleStreamProjection<MedicalAnalysisDocument, Guid>
{
    public MedicalAnalysisProjection()
    {
        IncludeType<MedicalAnalysisStarted>();
        IncludeType<MedicalAnalysisStopped>();
    }

    public override MedicalAnalysisDocument? Evolve(MedicalAnalysisDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            MedicalAnalysisStarted started => new MedicalAnalysisDocument(
                id,
                started.AnalysisId,
                started.CharacterSessionId,
                started.Finding,
                started.Conditions,
                started.OccurredAtUtc,
                started.OccurredAtUtc.AddSeconds(started.WaitSeconds),
                IsStopped: false,
                [.. (snapshot?.RecentStarts ?? []).Append(started.OccurredAtUtc).TakeLast(MedicalAnalysisRules.MaximumStarts)]),
            MedicalAnalysisStopped stopped when snapshot is not null && snapshot.AnalysisId == stopped.AnalysisId =>
                snapshot with { IsStopped = true },
            _ => snapshot
        };
}
