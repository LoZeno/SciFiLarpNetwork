using Marten;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>Ends challenges that nobody plays any more: their time or their session is over.</summary>
internal sealed class HackingChallengeEnds(AttributedSessionFactory sessions, TimeProvider timeProvider)
{
    /// <returns>Whether this call ended the character's challenge.</returns>
    public Task<bool> EndIfOverAsync(Guid characterId, CancellationToken cancellationToken) =>
        LostRaces.RetriedAsync(async () =>
        {
            await using var session = sessions.OpenSession(characterId.ToString("D"));
            var stream = await session.Events.FetchForWriting<HackingChallengeDocument>(
                HackingChallengeRules.StreamId(characterId), cancellationToken);
            if (stream.Aggregate is not { IsRunning: true } challenge
                || await FindEndAsync(session, challenge, cancellationToken) is not { } end)
            {
                return false;
            }

            session.CorrelationId = challenge.ChallengeId.ToString("D");
            stream.AppendOne(end);
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });

    /// <returns>The characters in a challenge.</returns>
    public async Task<IReadOnlyList<Guid>> RunningCharactersAsync(CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.Query<HackingChallengeDocument>()
            .Where(challenge => challenge.Outcome == ChallengeOutcome.Running)
            .Select(challenge => challenge.CharacterId)
            .ToListAsync(cancellationToken);
    }

    private async Task<HackingChallengeEnded?> FindEndAsync(IQuerySession session, HackingChallengeDocument challenge,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var deadline = challenge.Terms.DeadlineUtc;
        var characterSession =
            await session.LoadAsync<CharacterSessionDocument>(challenge.CharacterSessionId, cancellationToken);
        var liveUntil = characterSession?.ExpiresAtUtc
                        ?? await session.FindHackingSessionEndAsync(challenge.CharacterSessionId, cancellationToken);
        var sessionEnd = liveUntil
                         ?? await SessionEndAsync(session, challenge.CharacterSessionId, now, cancellationToken);
        return sessionEnd <= now && sessionEnd < deadline ? challenge.FailedBy(ChallengeFailure.SessionEnded, sessionEnd)
            : liveUntil is null || now > deadline + HackingChallengeRules.LateKeys
                ? challenge.FailedBy(ChallengeFailure.OutOfTime, deadline)
            : null;
    }

    /// <summary>A session that expired is ended only by the next request, so its expiry can be earlier than its recorded
    /// end.</summary>
    private static async Task<DateTimeOffset> SessionEndAsync(IQuerySession session, Guid sessionId,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var events = (await session.Events.FetchStreamAsync(sessionId, token: cancellationToken))
            .Select(e => e.Data).ToArray();
        return events.Select(TimeLimit).OfType<DateTimeOffset>().Append(now).Min();

        static DateTimeOffset? TimeLimit(object e) =>
            e switch
            {
                CharacterSessionStarted started => started.ExpiresAtUtc,
                CharacterSessionEnded ended => ended.OccurredAtUtc,
                HackingSessionStarted started => started.ExpiresAtUtc,
                HackingSessionEnded ended => ended.OccurredAtUtc,
                _ => null
            };
    }
}
