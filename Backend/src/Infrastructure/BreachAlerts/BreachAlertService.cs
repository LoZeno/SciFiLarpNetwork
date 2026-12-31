using Marten;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

internal sealed class BreachAlertService(AttributedSessionFactory sessions, IDocumentStore store, TimeProvider timeProvider)
    : IBreachAlertService
{
    public async Task<IReadOnlyList<BreachAlert>> ListAsync(Guid characterSessionId, CancellationToken cancellationToken)
    {
        await using var session = store.QuerySession();
        var alerts = await session.FindReachableAlertsAsync(characterSessionId, cancellationToken);
        if (alerts.Count == 0)
        {
            return [];
        }

        var challenge = await session.LoadAsync<HackingChallengeDocument>(
            HackingChallengeRules.StreamId(alerts[0].DefenderId), cancellationToken);
        var findings = (await session.LoadManyAsync<HackerDayFindingsDocument>(cancellationToken,
                alerts.Select(alert => alert.HackerDayId).Distinct().ToArray()))
            .ToDictionary(found => found.Id);
        var now = timeProvider.GetUtcNow();
        return
        [
            .. alerts.Select(alert => ForDefender(alert, findings.GetValueOrDefault(alert.HackerDayId),
                challenge?.CooldownLeft(HackingTarget.TrackedHacker, alert.HackerDayId, now)))
        ];
    }

    public Task MarkSeenAsync(Guid characterSessionId, IReadOnlyCollection<Guid> alertIds,
        CancellationToken cancellationToken) =>
        LostRaces.RetriedAsync(() => TryMarkSeenAsync(characterSessionId, alertIds, cancellationToken));

    /// <returns>Whether there was anything to mark.</returns>
    private async Task<bool> TryMarkSeenAsync(Guid characterSessionId, IReadOnlyCollection<Guid> alertIds,
        CancellationToken cancellationToken)
    {
        await using var query = store.QuerySession();
        var unseen = (await query.FindReachableAlertsAsync(characterSessionId, cancellationToken))
            .Where(alert => !alert.IsSeen && alertIds.Contains(alert.Id))
            .ToArray();
        if (unseen.Length == 0)
        {
            return false;
        }

        await using var session = sessions.OpenSession(unseen[0].DefenderId.ToString("D"));
        foreach (var alert in unseen)
        {
            session.Events.Append(alert.Id,
                new BreachAlertSeen(alert.Id, alert.DefenderId, alert.NetworkId, timeProvider.GetUtcNow()));
        }

        await session.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static BreachAlert ForDefender(BreachAlertDocument alert, HackerDayFindingsDocument? found, TimeSpan? cooldownLeft) =>
        new(alert.Id,
            alert.OriginTargetId,
            alert.IsRemote ? null : alert.DeviceName,
            alert.RaisedAtUtc,
            !alert.IsSeen,
            cooldownLeft,
            found?.Origins.FirstOrDefault(origin => origin.AlertId == alert.Id)?.DeviceName,
            [
                .. (found?.Things ?? []).Where(thing => thing.AlertId == alert.Id).Reverse().Select(thing => new BreachFinding(
                    thing.Finding.Thing.Target, thing.Finding.Thing.NodeLabel, thing.Finding.Thing.Name, thing.Finding.Actions,
                    thing.FoundAtUtc))
            ]);
}
