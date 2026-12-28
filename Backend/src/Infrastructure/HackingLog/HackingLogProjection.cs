using JasperFx.Events;
using Marten;
using Marten.Events.Projections;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog;

/// <summary>Writes one entry of the hacking log for each event that game masters should hear about.</summary>
public partial class HackingLogProjection : EventProjection
{
    public HackingLogProjection() => Options.DeleteViewTypeOnTeardown<HackingLogEntryDocument>();

    public override ValueTask ApplyAsync(IDocumentOperations operations, IEvent e, CancellationToken cancellation)
    {
        if (ToEntry(e) is { } entry)
        {
            operations.Store(entry);
        }

        return ValueTask.CompletedTask;
    }

    private static HackingLogEntryDocument? ToEntry(IEvent e) =>
        e.Data switch
        {
            HackingChallengeStarted started => ChallengeEntry(e, started.OccurredAtUtc, HackingLogEntryKind.ChallengeStarted,
                started.Target, started.TargetId, ChallengeFacts.Of(started)) with
            {
                ChallengeId = started.ChallengeId,
                CharacterId = started.CharacterId
            },
            HackingChallengeEnded ended => ChallengeEntry(e, ended.OccurredAtUtc, KindOf(ended.Outcome),
                ended.Target, ended.TargetId, ended.Facts) with
            {
                ChallengeId = ended.ChallengeId,
                CharacterId = ended.CharacterId,
                Failure = ended.Failure
            },
            DatapadItemHacked hacked => new HackingLogEntryDocument(e.Id, e.Sequence, hacked.OccurredAtUtc,
                HackingLogEntryKind.TargetOpened, hacked.Target, hacked.ItemId, hacked.ItemName,
                CatalogNames.Normalize(hacked.ItemName))
            {
                CharacterId = hacked.CharacterId,
                NetworkId = hacked.NetworkId,
                DeviceId = hacked.DeviceId,
                DatapadId = hacked.DatapadId,
                ChallengeId = hacked.ChallengeId,
                Difficulty = hacked.Level
            },
            _ => null
        };

    private static HackingLogEntryDocument ChallengeEntry(IEvent e, DateTimeOffset occurredAtUtc, HackingLogEntryKind kind,
        HackingTarget target, Guid targetId, ChallengeFacts facts) =>
        new(e.Id, e.Sequence, occurredAtUtc, kind, target, targetId, facts.TargetName, CatalogNames.Normalize(facts.TargetName))
        {
            ListedUnderUtc = facts.StartedAtUtc ?? occurredAtUtc,
            NetworkId = facts.NetworkId,
            DeviceId = facts.DeviceId,
            DatapadId = facts.DatapadId,
            Difficulty = facts.Difficulty,
            CharacterLevel = facts.CharacterLevel,
            PlugName = facts.PlugName
        };

    private static HackingLogEntryKind KindOf(ChallengeOutcome outcome) =>
        outcome switch
        {
            ChallengeOutcome.Succeeded => HackingLogEntryKind.ChallengeSucceeded,
            ChallengeOutcome.Failed => HackingLogEntryKind.ChallengeFailed,
            ChallengeOutcome.TargetChanged => HackingLogEntryKind.ChallengeTargetChanged,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A challenge never ends as this.")
        };
}
