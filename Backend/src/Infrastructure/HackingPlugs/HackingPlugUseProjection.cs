using JasperFx.Events;
using Marten;
using Marten.Events.Projections;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>Lists the uses of the plugs, so a history page reads no event stream.</summary>
public partial class HackingPlugUseProjection : EventProjection
{
    public HackingPlugUseProjection() => Options.DeleteViewTypeOnTeardown<HackingPlugUseDocument>();

    public override ValueTask ApplyAsync(IDocumentOperations operations, IEvent e, CancellationToken cancellation)
    {
        if (e.Data is HackingPlugUsed used)
        {
            operations.Store(new HackingPlugUseDocument(e.Id, used.PlugId, used.ChallengeId, used.CharacterId, used.Target,
                used.Power.Kind, used.OccurredAtUtc, used.Power.TrackingDifficulty(used.HackingLevel), used.BreachId));
        }

        return ValueTask.CompletedTask;
    }
}
