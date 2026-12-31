using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

/// <summary>
/// The hacker behind an alert. The target is the alert itself to find what was hacked, or its
/// <see cref="BreachAlertDocument.OriginTargetId"/> to find where a remote breach came from.
/// </summary>
internal sealed class TrackedHackerChallengeTarget(TimeProvider timeProvider) : IChallengeTarget
{
    public HackingTarget Kind => HackingTarget.TrackedHacker;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken)
    {
        if (await FindAlertAsync(session, actor, targetId, cancellationToken) is not { } alert)
        {
            return null;
        }

        var span = await LoadSpanAsync(session, alert, cancellationToken);
        var findings = await session.LoadAsync<HackerDayFindingsDocument>(alert.HackerDayId, cancellationToken);
        return new ChallengeTargetState(
            alert.HackerName,
            await DifficultyAsync(session, alert, span, cancellationToken),
            Version: findings?.Version ?? 0,
            CooldownId: alert.HackerDayId,
            HasNothingLeft: targetId == alert.Id
                ? FindNewest(span, findings) is null
                : findings?.Origins.Any(origin => origin.AlertId == alert.Id) == true);
    }

    /// <summary>
    /// Appends the finding at the version of the findings that <paramref name="state"/> was read from. When a colleague found
    /// something meanwhile, the save loses its race and the command runs again, so nothing is found twice.
    /// </summary>
    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        Guid? challengeId, CancellationToken cancellationToken)
    {
        if (await FindAlertAsync(session, actor, targetId, cancellationToken) is not { } alert)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        object found;
        if (targetId == alert.Id)
        {
            var findings = state.Version == 0
                ? null
                : await session.Events.AggregateStreamAsync<HackerDayFindingsDocument>(alert.HackerDayId, state.Version,
                    token: cancellationToken);
            var newest = FindNewest(await LoadSpanAsync(session, alert, cancellationToken), findings)
                         ?? throw new InvalidOperationException("What was left to find cannot go away at the same version.");
            found = new HackedThingFound(alert.Id, alert.DefenderId, alert.NetworkId, alert.BreachId, challengeId!.Value,
                newest, now);
        }
        else
        {
            found = new HackOriginFound(alert.Id, alert.DefenderId, alert.NetworkId, alert.BreachId, challengeId!.Value,
                alert.HackerName, alert.DeviceId, alert.DeviceName, now);
        }

        session.Events.Append(alert.HackerDayId, state.Version + 1, found);
    }

    private static async Task<BreachAlertDocument?> FindAlertAsync(IQuerySession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken) =>
        (await session.FindReachableAlertsAsync(actor.CharacterSessionId, cancellationToken))
        .FirstOrDefault(alert => alert.Id == targetId || alert.OriginTargetId == targetId);

    private static HackedThingFinding? FindNewest(TrackedSpan span, HackerDayFindingsDocument? findings) =>
        HackedActs.FindNewest(span.Acts, [.. (findings?.Things ?? []).Select(thing => thing.Finding)]);

    private static async Task<TrackedSpan> LoadSpanAsync(IQuerySession session, BreachAlertDocument alert,
        CancellationToken cancellationToken)
    {
        var events = await session.Events.FetchStreamAsync(BreachRules.StreamId(alert.HackerId, alert.NetworkId),
            token: cancellationToken);
        return TrackedSpan.Of([.. events.Select(stored => stored.Data)], alert.GameDay, alert.BreachId);
    }

    /// <returns>The highest of the hacker's level and what each plug used in the span makes of it.</returns>
    private static async Task<int> DifficultyAsync(IQuerySession session, BreachAlertDocument alert, TrackedSpan span,
        CancellationToken cancellationToken)
    {
        var uses = await session.Query<HackingPlugUseDocument>()
            .Where(use => use.CharacterId == alert.HackerId)
            .ToListAsync(cancellationToken);
        return uses
            .Where(use => (use.BreachId is { } breachId && span.BreachIds.Contains(breachId))
                          || span.OpeningChallengeIds.Contains(use.ChallengeId))
            .Select(use => use.TrackingDifficulty)
            .Append(span.HackerLevel)
            .Max();
    }
}
