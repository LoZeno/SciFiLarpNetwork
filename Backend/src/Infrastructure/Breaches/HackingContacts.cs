using Marten;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Records that the server heard from the page of a hacking session. The time since the last contact then counts as time inside
/// the network, when it is open, and may bring its defenders a roll (SPEC-70).
/// </summary>
internal sealed class HackingContacts(
    AttributedSessionFactory sessions,
    BreachAlertRolls rolls,
    TimeProvider timeProvider)
{
    /// <summary>
    /// A page asks for many things at once, such as pictures. A gap this short is left for the next contact to count, so those
    /// requests do not race each other.
    /// </summary>
    private static readonly TimeSpan ShortestGap = TimeSpan.FromSeconds(1);

    /// <param name="hacking">A session that was not silent for too long: a gap that ended it never counts.</param>
    public Task RecordAsync(HackingSessionDocument hacking, CancellationToken cancellationToken) =>
        LostRaces.RetriedAsync(async () =>
        {
            await using var session = sessions.OpenSession(hacking.CharacterId.ToString("D"));
            var dayId = BreachAlertIds.HackerDay(hacking.CharacterId, hacking.NetworkId, hacking.GameDay);

            // Read before the last contact: of two requests at the same moment, one then loses the race for the revision of
            // this document, and the same gap is never counted twice.
            var day = await session.LoadAsync<HackerDayTimeDocument>(dayId, cancellationToken)
                      ?? new HackerDayTimeDocument { Id = dayId };
            var last = await session.LoadAsync<HackingContactDocument>(hacking.Id, cancellationToken);
            var breach = await session.LoadAsync<BreachDocument>(
                BreachRules.StreamId(hacking.CharacterId, hacking.NetworkId), cancellationToken);
            var now = timeProvider.GetUtcNow();
            if (last is not null && now - last.LastHeardAtUtc < ShortestGap)
            {
                return false;
            }

            if (last is not null && breach.IsOpenIn(hacking.Id) && now > Later(last.LastHeardAtUtc, breach.StartedAtUtc))
            {
                var before = day.Inside;
                day.Inside += now - Later(last.LastHeardAtUtc, breach.StartedAtUtc);
                session.UpdateRevision(day, day.Version + 1);
                await rolls.RollAsync(session, breach, before, day.Inside, cancellationToken);
            }

            session.Store(new HackingContactDocument(hacking.Id, now));
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });

    private static DateTimeOffset Later(DateTimeOffset first, DateTimeOffset second) => first > second ? first : second;
}
