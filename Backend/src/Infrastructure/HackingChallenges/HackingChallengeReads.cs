using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

internal static class HackingChallengeReads
{
    extension(HackingChallengeDocument challenge)
    {
        public bool IsRunning => challenge.Outcome == ChallengeOutcome.Running;

        public bool IsOpenTo(ChallengeActor actor, Guid challengeId) =>
            challenge.ChallengeId == challengeId
            && challenge.CharacterSessionId == actor.In(challenge.Target).CharacterSessionId;

        public TimeSpan? CooldownLeft(HackingTarget target, Guid targetId, DateTimeOffset now) =>
            challenge.Cooldowns
                .Where(cooldown => cooldown.Target == target && cooldown.TargetId == targetId && cooldown.UntilUtc > now)
                .Select(cooldown => (TimeSpan?)(cooldown.UntilUtc - now))
                .Max();

        public HackingChallengeEnded EndedAs(ChallengeOutcome outcome, DateTimeOffset endedAtUtc) =>
            new(challenge.ChallengeId, challenge.CharacterId, challenge.Target, challenge.TargetId, challenge.Facts,
                outcome, Failure: null, CooldownUntilUtc: null, endedAtUtc);

        public HackingChallengeEnded FailedBy(ChallengeFailure failure, DateTimeOffset endedAtUtc) =>
            challenge.EndedAs(ChallengeOutcome.Failed, endedAtUtc) with
            {
                Failure = failure,
                CooldownUntilUtc =
                    HackingChallengeRules.CooldownUntil(challenge.Settings, challenge.Difficulty, endedAtUtc)
            };

        public HackingChallenge ForPlayer(DateTimeOffset now) =>
            new(challenge.ChallengeId,
                challenge.Target,
                challenge.TargetId,
                challenge.IsRunning ? SecondsUntil(challenge.Terms.DeadlineUtc, now) : 0,
                challenge.Terms.RequiredHits,
                challenge.Progress.Hits,
                challenge.Progress.NextKey,
                challenge.Terms.MaxKeystrokesPerSecond,
                challenge.Outcome,
                challenge.CooldownLeft(challenge.Target, challenge.CooldownId ?? challenge.TargetId, now));
    }

    private static int SecondsUntil(DateTimeOffset end, DateTimeOffset now) =>
        (int)Math.Max(0, Math.Ceiling((end - now).TotalSeconds));
}
