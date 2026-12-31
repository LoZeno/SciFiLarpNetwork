using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

public partial class HackingChallengeProjection : SingleStreamProjection<HackingChallengeDocument, Guid>
{
    public HackingChallengeProjection()
    {
        IncludeType<HackingChallengeStarted>();
        IncludeType<HackingChallengeKeysPlayed>();
        IncludeType<HackingChallengeEnded>();
    }

    public override HackingChallengeDocument? Evolve(HackingChallengeDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            HackingChallengeStarted started => new HackingChallengeDocument(
                id,
                started.ChallengeId,
                started.CharacterId,
                started.CharacterSessionId,
                started.Target,
                started.TargetId,
                ChallengeFacts.Of(started),
                started.Bonus,
                started.Difficulty,
                started.Settings,
                started.Terms,
                ChallengeProgress.Start(started.Characters, started.OccurredAtUtc),
                ChallengeOutcome.Running,
                snapshot?.Cooldowns ?? [],
                CharacterStartLimit.Append(snapshot?.RecentStarts ?? [], started.OccurredAtUtc),
                started.CooldownId)
            {
                RemoteBonus = started.RemoteBonus
            },
            HackingChallengeKeysPlayed played when snapshot is not null => snapshot with { Progress = played.Progress },
            HackingChallengeEnded ended when snapshot is not null =>
                snapshot with { Outcome = ended.Outcome, Cooldowns = CooldownsAfter(snapshot, ended) },
            _ => snapshot
        };

    private static IReadOnlyList<TargetCooldown> CooldownsAfter(HackingChallengeDocument challenge,
        HackingChallengeEnded ended) =>
        ended.CooldownUntilUtc is { } until
            ?
            [
                .. challenge.Cooldowns.Where(cooldown => cooldown.UntilUtc > ended.OccurredAtUtc),
                new TargetCooldown(ended.Target, challenge.CooldownId ?? ended.TargetId, until)
            ]
            : challenge.Cooldowns;
}
