using Marten;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>Starts challenges. Everything they are played by is worked out here, from what the server knows now.</summary>
internal sealed class HackingChallengeStarts(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    HackingChallengeEnds ends,
    IEnumerable<IChallengeTarget> targets,
    IHackingPlugUses plugs,
    ICharacterGameFlagService gameFlags,
    IGameSettingsService<HackingSettings> hackingSettings,
    TimeProvider timeProvider)
{
    private const string Action = "hacking-challenge/start";

    /// <summary>The record version saved with a request that opened an unprotected target; one that started a challenge
    /// has <see cref="ChallengeStarted"/>.</summary>
    private const long NoChallenge = 0;

    private const long ChallengeStarted = 1;

    /// <returns><see langword="null"/> when another command was saved first and nothing was written.</returns>
    public async Task<StartAttempt?> TryStartAsync(ChallengeActor requester, ChallengeStart start,
        CancellationToken cancellationToken)
    {
        var actor = requester.In(start.Target);
        if (start.RequestId == Guid.Empty)
        {
            return StartAttempt.Refused(ChallengeRefusal.InvalidRequestId);
        }

        var request = ClientRequest.Create(actor.CharacterId, Action, start.RequestId,
            new { start.Target, start.TargetId, start.PlugCode });
        await using var session = sessions.OpenSession(actor.CharacterId.ToString("D"));
        if (await FindRepeatedAsync(session, request, cancellationToken) is { } repeated)
        {
            return repeated;
        }

        if (await gameFlags.GetLevelWithAccessAsync(actor.CharacterId, HackingChallengeRules.LevelFlag(start.Target),
                cancellationToken) is not { } characterLevel)
        {
            return StartAttempt.Refused(HackingChallengeRules.IsTracking(start.Target)
                ? ChallengeRefusal.TrackingNotAllowed
                : ChallengeRefusal.HackingNotAllowed);
        }

        if (targets.FirstOrDefault(target => target.Kind == start.Target) is not { } target
            || await target.FindAsync(session, actor, start.TargetId, cancellationToken) is not { } targetState)
        {
            return await RefusedUnlessRepeatedAsync(session, request,
                StartAttempt.Refused(requester.LacksBreachFor(start.Target)
                    ? ChallengeRefusal.BreachEnded
                    : ChallengeRefusal.TargetNotFound),
                cancellationToken);
        }

        if (targetState.Refusal is { } targetRefusal)
        {
            return await RefusedUnlessRepeatedAsync(session, request, StartAttempt.Refused(targetRefusal), cancellationToken);
        }

        var settings = await hackingSettings.GetAsync(cancellationToken);
        if (targetState.IsClosed(start.Target) && actor.BridgeTo(start) is var (fromNetworkId, toNetworkId))
        {
            if (!await session.HasBridgeAsync(fromNetworkId, toNetworkId, cancellationToken))
            {
                return await RefusedUnlessRepeatedAsync(session, request, StartAttempt.Refused(ChallengeRefusal.BridgeGone),
                    cancellationToken);
            }

            targetState = targetState.ThroughBridge(settings.Values.RemoteDifficultyBonus);
        }

        return HackingChallengeRules.Difficulty(targetState.Level, targetState.Bonus) == 0
            ? await TryOpenUnprotectedAsync(session, actor, start, request, target, targetState, cancellationToken)
            : await TryStartChallengeAsync(session, actor, start, request, target, targetState, characterLevel, settings,
                cancellationToken);
    }

    public async Task<ChallengeStartClosure> CloseAsync(ChallengeActor actor, Guid requestId, CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return new ChallengeStartClosure(ChallengeRefusal.InvalidRequestId);
        }

        return await requests.CloseAsync(actor.CharacterId, Action, requestId, cancellationToken) is { } first
            ? new ChallengeStartClosure(null, Succeeded: true, first.RecordVersion == NoChallenge ? null : first.RecordId)
            : new ChallengeStartClosure(null);
    }

    private async Task<StartAttempt?> TryOpenUnprotectedAsync(IDocumentSession session, ChallengeActor actor,
        ChallengeStart start, ClientRequest request, IChallengeTarget target, ChallengeTargetState targetState,
        CancellationToken cancellationToken)
    {
        await target.OpenAsync(session, actor, start.TargetId, targetState, won: null, cancellationToken);
        requests.SaveResult(session, request, new SavedClientRequest(Guid.Empty, NoChallenge));
        if (!await session.TrySaveFirstAsync(cancellationToken))
        {
            return null;
        }

        if (start.Target == HackingTarget.Network)
        {
            // The new breach may have ended an earlier one with a challenge still running in it.
            await ends.EndIfOverAsync(actor.CharacterId, cancellationToken);
        }

        return StartAttempt.OpenedWithoutChallenge;
    }

    private async Task<StartAttempt?> TryStartChallengeAsync(IDocumentSession session, ChallengeActor actor,
        ChallengeStart start, ClientRequest request, IChallengeTarget target, ChallengeTargetState targetState,
        int characterLevel, GameSettingsSection<HackingSettings> settings, CancellationToken cancellationToken)
    {
        await ends.EndIfOverAsync(actor.CharacterId, cancellationToken);
        var stream = await session.Events.FetchForWriting<HackingChallengeDocument>(
            HackingChallengeRules.StreamId(actor.CharacterId), cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (stream.Aggregate is { } latest && FindRefusal(latest, start, targetState, now) is { } refusal)
        {
            return await RefusedUnlessRepeatedAsync(session, request, refusal, cancellationToken);
        }

        var challengeId = Guid.NewGuid();
        session.CorrelationId = challengeId.ToString("D");
        var difficulty = HackingChallengeRules.Difficulty(targetState.Level, targetState.Bonus);
        var plug = await ApplyPlugAsync(session, start.PlugCode,
            new PlugChallenge(challengeId, actor.CharacterId, characterLevel, start.Target, difficulty, actor.BreachId),
            cancellationToken);
        if (plug?.Refusal is { } plugRefusal)
        {
            return await RefusedUnlessRepeatedAsync(session, request,
                new StartAttempt(null, new ChallengeAnswer(ChallengeRefusal.PlugRefused, PlugRefusal: plugRefusal)),
                cancellationToken);
        }

        var started = Started(actor, start, targetState, challengeId, characterLevel, plug?.Plug, settings, now);
        stream.AppendOne(started);
        if (plug?.Plug?.Power.Kind == PlugKind.Guarantee)
        {
            await target.OpenAsync(session, actor, start.TargetId, targetState,
                new WonChallenge(challengeId, difficulty - targetState.RemoteBonus), cancellationToken);
            stream.AppendOne(new HackingChallengeEnded(challengeId, actor.CharacterId, start.Target, start.TargetId,
                ChallengeFacts.Of(started), ChallengeOutcome.Succeeded, Failure: null, CooldownUntilUtc: null, now));
        }

        requests.SaveResult(session, request, new SavedClientRequest(challengeId, ChallengeStarted));
        return await session.TrySaveFirstAsync(cancellationToken) ? StartAttempt.Started(challengeId) : null;
    }

    /// <returns><see langword="null"/> when the player used no plug.</returns>
    private async Task<PlugApplication?> ApplyPlugAsync(IDocumentSession session, string? code, PlugChallenge challenge,
        CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(code) ? null : await plugs.ApplyAsync(session, code, challenge, cancellationToken);

    private static HackingChallengeStarted Started(ChallengeActor actor, ChallengeStart start, ChallengeTargetState target,
        Guid challengeId, int characterLevel, AppliedPlug? plug, GameSettingsSection<HackingSettings> settings,
        DateTimeOffset now)
    {
        var values = settings.Values;
        var difficulty = HackingChallengeRules.Difficulty(target.Level, target.Bonus);
        var effectiveLevel = plug?.EffectiveLevel ?? characterLevel;
        var terms = new ChallengeTerms(
            HackingRules.RequiredHits(values, difficulty),
            values.MaxKeystrokesPerSecond,
            values.PenaltyCharacterCount,
            now.AddSeconds(HackingRules.DurationSeconds(values, effectiveLevel)));
        var networkId = start.Target == HackingTarget.Network ? start.TargetId : actor.NetworkId;
        return new HackingChallengeStarted(challengeId, actor.CharacterId, actor.CharacterSessionId, networkId, actor.DeviceId,
            start.Target, start.TargetId, target.Name, target.DatapadId, target.Level, target.Bonus, difficulty,
            characterLevel, effectiveLevel, plug?.PlugId, plug?.Name, values, settings.Version, terms,
            ChallengeCharacters.Draw(values.PenaltyCharacterCount), now)
        {
            BreachId = actor.BreachId,
            RemoteBonus = target.RemoteBonus,
            CooldownId = target.CooldownId
        };
    }

    private static StartAttempt? FindRefusal(HackingChallengeDocument latest, ChallengeStart start,
        ChallengeTargetState target, DateTimeOffset now) =>
        latest.IsRunning ? StartAttempt.Refused(ChallengeRefusal.AlreadyRunning)
        : latest.CooldownLeft(start.Target, target.CooldownId ?? start.TargetId, now) is { } cooldown
            ? StartAttempt.Refused(ChallengeRefusal.Cooldown, cooldown)
        : CharacterStartLimit.WaitBeforeStart(latest.RecentStarts, now) is { } wait
            ? StartAttempt.Refused(ChallengeRefusal.TooManyStarts, wait)
        : null;

    /// <summary>
    /// Another copy of the request may have been saved after its id was looked up. What it did, such as spending the plug or
    /// opening the target, is then the reason for the refusal.
    /// </summary>
    private static async Task<StartAttempt> RefusedUnlessRepeatedAsync(IQuerySession session, ClientRequest request,
        StartAttempt refusal, CancellationToken cancellationToken) =>
        await FindRepeatedAsync(session, request, cancellationToken) ?? refusal;

    /// <returns>The answer to a request id used before, or <see langword="null"/> when it is new.</returns>
    private static async Task<StartAttempt?> FindRepeatedAsync(IQuerySession session, ClientRequest request,
        CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated when first is not null => first.RecordVersion == NoChallenge
                ? StartAttempt.OpenedWithoutChallenge
                : StartAttempt.Started(first.RecordId),
            ClientRequestMatch.Cancelled => StartAttempt.Refused(ChallengeRefusal.RequestCancelled),
            _ => StartAttempt.Refused(ChallengeRefusal.RequestIdInUse)
        };
    }
}
