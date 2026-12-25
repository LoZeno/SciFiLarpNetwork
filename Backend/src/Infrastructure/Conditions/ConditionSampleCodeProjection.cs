using JasperFx.Events;
using Marten;
using Marten.Events.Projections;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions;

/// <summary>
/// Finds a condition by sample code. A code is inserted, never stored over another, so saving one that another condition
/// has just taken fails.
/// </summary>
public partial class ConditionSampleCodeProjection : EventProjection
{
    public ConditionSampleCodeProjection() => Options.DeleteViewTypeOnTeardown<ConditionSampleCodeDocument>();

    public override ValueTask ApplyAsync(IDocumentOperations operations, IEvent e, CancellationToken cancellation)
    {
        switch (e.Data)
        {
            case ConditionSampleCodeAdded added:
                operations.Insert(new ConditionSampleCodeDocument(added.SampleCode, added.ConditionId));
                break;
            case ConditionSampleCodeRemoved removed:
                operations.Delete<ConditionSampleCodeDocument>(removed.SampleCode);
                break;
        }

        return ValueTask.CompletedTask;
    }
}
