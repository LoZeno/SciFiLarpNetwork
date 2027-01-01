using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>
/// Everything a character does in its challenges is appended to one stream, so of two overlapping commands the later one
/// runs again on the state the first one left.
/// </summary>
internal sealed class HackingChallengeService(
    AttributedSessionFactory sessions,
    HackingChallengeStarts starts,
    HackingChallengeEnds ends,
    IEnumerable<IChallengeTarget> targets,
    TimeProvider timeProvider) : IHackingChallengeService
{
    private const int Attempts = 10;

    public async Task<ChallengeAnswer> StartAsync(ChallengeActor actor, ChallengeStart start,
        CancellationToken cancellationToken = default)
    {
        var attempt = await RepeatedAsync(() => starts.TryStartAsync(actor, start, cancellationToken))
                      ?? StartAttempt.Refused(ChallengeRefusal.ConcurrentChange);
        return attempt.StartedId is { } challengeId
            ? await ReadAsync(actor, challengeId, cancellationToken)
            : attempt.Answer!;
    }

    public Task<ChallengeStartClosure> CloseStartAsync(ChallengeActor actor, Guid requestId,
        CancellationToken cancellationToken = default) =>
        starts.CloseAsync(actor, requestId, cancellationToken);

    public async Task<HackingChallenge?> FindRunningAsync(ChallengeActor actor, CancellationToken cancellationToken = default)
    {
        await ends.EndIfOverAsync(actor.CharacterId, cancellationToken);
        return await LoadAsync(actor, cancellationToken) is { IsRunning: true } challenge
               && challenge.IsOpenTo(actor, challenge.ChallengeId)
            ? challenge.ForPlayer(timeProvider.GetUtcNow())
            : null;
    }

    public async Task<ChallengeAnswer> GetAsync(ChallengeActor actor, Guid challengeId,
        CancellationToken cancellationToken = default)
    {
        await ends.EndIfOverAsync(actor.CharacterId, cancellationToken);
        return await ReadAsync(actor, challengeId, cancellationToken);
    }

    public async Task<ChallengeAnswer> PlayAsync(ChallengeActor actor, Guid challengeId, KeyGroup group,
        CancellationToken cancellationToken = default) =>
        group.FirstKey < 1 || group.Keys.Length > HackingChallengeRules.MaximumKeysInGroup
            ? new ChallengeAnswer(ChallengeRefusal.InvalidKeys)
            : await ChangeAsync(actor, challengeId,
                (session, stream, challenge) => PlayAsync(session, stream, challenge, actor, group, cancellationToken),
                cancellationToken);

    public Task<ChallengeAnswer> GiveUpAsync(ChallengeActor actor, Guid challengeId,
        CancellationToken cancellationToken = default) =>
        ChangeAsync(actor, challengeId, (_, stream, challenge) =>
        {
            var now = timeProvider.GetUtcNow();
            stream.AppendOne(now < challenge.Terms.DeadlineUtc
                ? challenge.FailedBy(ChallengeFailure.GivenUp, now)
                : challenge.FailedBy(ChallengeFailure.OutOfTime, challenge.Terms.DeadlineUtc));
            return Task.FromResult<ChallengeRefusal?>(null);
        }, cancellationToken);

    /// <summary>
    /// Runs <paramref name="change"/> on a running challenge and saves what it appended. A challenge that ended before is
    /// only read.
    /// </summary>
    private async Task<ChallengeAnswer> ChangeAsync(ChallengeActor actor, Guid challengeId,
        Func<IDocumentSession, IEventStream<HackingChallengeDocument>, HackingChallengeDocument, Task<ChallengeRefusal?>> change,
        CancellationToken cancellationToken)
    {
        await ends.EndIfOverAsync(actor.CharacterId, cancellationToken);
        return await RepeatedAsync(() => TryChangeAsync(actor, challengeId, change, cancellationToken))
               ?? new ChallengeAnswer(ChallengeRefusal.ConcurrentChange);
    }

    /// <returns><see langword="null"/> when another command was saved first and nothing was written.</returns>
    private async Task<ChallengeAnswer?> TryChangeAsync(ChallengeActor actor, Guid challengeId,
        Func<IDocumentSession, IEventStream<HackingChallengeDocument>, HackingChallengeDocument, Task<ChallengeRefusal?>> change,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(actor.CharacterId.ToString("D"));
        session.CorrelationId = challengeId.ToString("D");
        var stream = await session.Events.FetchForWriting<HackingChallengeDocument>(
            HackingChallengeRules.StreamId(actor.CharacterId), cancellationToken);
        if (stream.Aggregate is not { IsRunning: true } challenge || !challenge.IsOpenTo(actor, challengeId))
        {
            return await ReadAsync(actor, challengeId, cancellationToken);
        }

        return await change(session, stream, challenge) is { } refusal ? new ChallengeAnswer(refusal)
            : await session.TrySaveFirstAsync(cancellationToken) ? await ReadAsync(actor, challengeId, cancellationToken)
            : null;
    }

    private async Task<ChallengeRefusal?> PlayAsync(IDocumentSession session, IEventStream<HackingChallengeDocument> stream,
        HackingChallengeDocument challenge, ChallengeActor actor, KeyGroup group, CancellationToken cancellationToken)
    {
        var alreadyHandled = challenge.Progress.NextKey - group.FirstKey;
        if (alreadyHandled < 0)
        {
            return ChallengeRefusal.KeysMissing;
        }

        var now = timeProvider.GetUtcNow();
        var newKeys = group.Keys[Math.Min(alreadyHandled, group.Keys.Length)..];
        var progress = ChallengeKeys.Play(challenge.Progress, challenge.Terms, newKeys, now);
        if (progress.NextKey > challenge.Progress.NextKey)
        {
            stream.AppendOne(new HackingChallengeKeysPlayed(challenge.ChallengeId, challenge.CharacterId,
                challenge.Progress.NextKey, progress.NextKey - 1, progress, now));
        }

        if (progress.IsWon(challenge.Terms))
        {
            stream.AppendOne(challenge.EndedAs(await OpenAsync(session, challenge, actor, cancellationToken), now));
        }
        else if (group.NoneLeft && now >= challenge.Terms.DeadlineUtc)
        {
            stream.AppendOne(challenge.FailedBy(ChallengeFailure.OutOfTime, challenge.Terms.DeadlineUtc));
        }

        return null;
    }

    /// <summary>Opens the target, if it is still there and no harder than what was played.</summary>
    /// <returns>How the won challenge ends.</returns>
    private async Task<ChallengeOutcome> OpenAsync(IDocumentSession session, HackingChallengeDocument challenge, ChallengeActor actor,
        CancellationToken cancellationToken)
    {
        var player = actor.In(challenge.Target);
        if (targets.FirstOrDefault(target => target.Kind == challenge.Target) is not { } target
            || await target.FindAsync(session, player, challenge.TargetId, cancellationToken) is not { } targetNow
            || (!HackingChallengeRules.IsTracking(challenge.Target)
                && HackingChallengeRules.Difficulty(targetNow.Level, challenge.Bonus) > challenge.Difficulty))
        {
            return ChallengeOutcome.TargetChanged;
        }

        if (targetNow.Refusal is { } refusal)
        {
            return refusal == ChallengeRefusal.NothingToTrack ? ChallengeOutcome.NothingLeft : ChallengeOutcome.TargetChanged;
        }

        await target.OpenAsync(session, player, challenge.TargetId, targetNow,
            new WonChallenge(challenge.ChallengeId, challenge.Difficulty - challenge.RemoteBonus), cancellationToken);
        return ChallengeOutcome.Succeeded;
    }

    /// <param name="attempt">Gives <see langword="null"/> when it lost a race, and then runs again from fresh state.</param>
    /// <returns><see langword="null"/> when every attempt lost.</returns>
    private static async Task<TResult?> RepeatedAsync<TResult>(Func<Task<TResult?>> attempt)
        where TResult : class
    {
        for (var tried = 0; tried < Attempts; tried++)
        {
            if (await attempt() is { } result)
            {
                return result;
            }
        }

        return null;
    }

    private async Task<ChallengeAnswer> ReadAsync(ChallengeActor actor, Guid challengeId, CancellationToken cancellationToken) =>
        await LoadAsync(actor, cancellationToken) is not { } challenge || challenge.ChallengeId != challengeId
            ? new ChallengeAnswer(ChallengeRefusal.ChallengeNotFound)
        : !challenge.IsOpenTo(actor, challengeId)
            ? new ChallengeAnswer(actor.LacksBreachFor(challenge.Target)
                ? ChallengeRefusal.BreachEnded
                : ChallengeRefusal.ChallengeNotFound)
        : challenge.Outcome == ChallengeOutcome.TargetChanged ? new ChallengeAnswer(ChallengeRefusal.TargetChanged)
        : challenge.Outcome == ChallengeOutcome.NothingLeft ? new ChallengeAnswer(ChallengeRefusal.NothingToTrack)
        : new ChallengeAnswer(null, challenge.ForPlayer(timeProvider.GetUtcNow()));

    private async Task<HackingChallengeDocument?> LoadAsync(ChallengeActor actor, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<HackingChallengeDocument>(
            HackingChallengeRules.StreamId(actor.CharacterId), cancellationToken);
    }
}
