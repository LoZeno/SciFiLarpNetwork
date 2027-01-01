using JasperFx.Events;
using Marten;
using Marten.Events;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Ends hacking sessions. The breach made in a session ends in the same commit, and a challenge still running in it then
/// fails. A session that was over by itself, expired or silent, ends as that and at that moment, whoever noticed it.
/// </summary>
internal sealed class HackingSessionEnds(
    AttributedSessionFactory sessions,
    HackingChallengeEnds challenges,
    TimeProvider timeProvider)
{
    /// <param name="reason"><see langword="null"/> to end the session only when it is over by itself.</param>
    /// <param name="refusal">The rule that stopped holding, for <see cref="HackingSessionEndReason.Refused"/>.</param>
    public async Task EndAsync(HackingSessionDocument hacking, HackingSessionEndReason? reason, SignInRefusal? refusal,
        CancellationToken cancellationToken)
    {
        await LostRaces.RetriedAsync(async () =>
        {
            await using var session = sessions.OpenSession(hacking.CharacterId.ToString("D"));

            // The session comes first: a breach that starts after this read makes the save lose its race.
            var stream = await session.Events.FetchForWriting<HackingSessionDocument>(hacking.Id, cancellationToken);
            var breach = await session.Events.FetchForWriting<BreachDocument>(
                BreachRules.StreamId(hacking.CharacterId, hacking.NetworkId), cancellationToken);
            await AppendEndAsync(session, stream, breach, reason, refusal, cancellationToken);
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });
        await challenges.EndIfOverAsync(hacking.CharacterId, cancellationToken);
    }

    public async Task EndDeviceSessionsAsync(Guid deviceId, HackingSessionEndReason reason,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<HackingSessionDocument> deviceSessions;
        await using (var query = sessions.QuerySession())
        {
            deviceSessions = await query.Query<HackingSessionDocument>()
                .Where(document => document.DeviceId == deviceId)
                .ToListAsync(cancellationToken);
        }

        foreach (var deviceSession in deviceSessions)
        {
            await EndAsync(deviceSession, reason, refusal: null, cancellationToken);
        }
    }

    /// <summary>Ends the remote breach of the character session, when it has one.</summary>
    public async Task EndRemoteAsync(Guid characterSessionId, HackingSessionEndReason reason, SignInRefusal? refusal,
        CancellationToken cancellationToken)
    {
        HackingSessionDocument? remote;
        await using (var query = sessions.QuerySession())
        {
            remote = await query.FindRemoteSessionAsync(characterSessionId, cancellationToken);
        }

        if (remote is not null)
        {
            await EndAsync(remote, reason, refusal, cancellationToken);
        }
    }

    /// <returns>The live sessions that are over by themselves.</returns>
    public async Task<IReadOnlyList<HackingSessionDocument>> FindOverAsync(CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        var live = await query.Query<HackingSessionDocument>().ToListAsync(cancellationToken);
        if (live.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. live.Select(hacking => hacking.Id)];
        var contacts = (await query.LoadManyAsync<HackingContactDocument>(cancellationToken, ids))
            .ToDictionary(contact => contact.Id);
        var now = timeProvider.GetUtcNow();
        return [.. live.Where(hacking => hacking.OwnEnd(contacts.GetValueOrDefault(hacking.Id)).AtUtc <= now)];
    }

    /// <summary>
    /// Appends the end of the session, and of its breach when it has one, to <paramref name="session"/>. A session that
    /// ended before is left alone.
    /// </summary>
    /// <param name="stream">The stream of the session, fetched for writing.</param>
    /// <param name="breach">The stream of the hacker's breaches of the session's network, fetched for writing.</param>
    /// <param name="reason"><see langword="null"/> to end the session only when it is over by itself.</param>
    public async Task AppendEndAsync(IDocumentSession session, IEventStream<HackingSessionDocument> stream,
        IEventStream<BreachDocument> breach, HackingSessionEndReason? reason, SignInRefusal? refusal,
        CancellationToken cancellationToken)
    {
        if (stream.Aggregate is not { } hacking)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var ownEnd = hacking.OwnEnd(await session.LoadAsync<HackingContactDocument>(hacking.Id, cancellationToken));
        var ended = ownEnd.AtUtc <= now ? Ended(ownEnd.Reason, null, ownEnd.AtUtc)
            : reason is { } given ? Ended(given, refusal, now)
            : null;
        if (ended is null)
        {
            return;
        }

        stream.AppendOne(ended);
        session.Delete<HackingContactDocument>(hacking.Id);
        if (breach.Aggregate.IsOpenIn(hacking.Id))
        {
            var open = breach.Aggregate;
            breach.AppendOne(new BreachEnded(open.BreachId, open.CharacterId, open.NetworkId, open.NetworkName, open.DeviceId,
                ended.Reason, open.StartedAtUtc, ended.OccurredAtUtc));
        }

        HackingSessionEnded Ended(HackingSessionEndReason why, SignInRefusal? rule, DateTimeOffset at) =>
            new(hacking.Id, hacking.CharacterId, hacking.DeviceId, why, rule, at);
    }
}
