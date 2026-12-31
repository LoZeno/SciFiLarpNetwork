using System.Diagnostics.CodeAnalysis;
using Marten;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal static class HackingSessionReads
{
    extension(HackingSessionDocument hacking)
    {
        /// <returns>When the session is over by itself, and why, if nothing ends it and its page stays silent.</returns>
        public (HackingSessionEndReason Reason, DateTimeOffset AtUtc) OwnEnd(HackingContactDocument? contact) =>
            contact?.LastHeardAtUtc + BreachRules.MaximumSilence is { } silentAt && silentAt < hacking.ExpiresAtUtc
                ? (HackingSessionEndReason.Silent, silentAt)
                : (HackingSessionEndReason.Expired, hacking.ExpiresAtUtc);
    }

    extension([NotNullWhen(true)] BreachDocument? breach)
    {
        public bool IsOpenIn(Guid sessionId) => breach is { EndedAtUtc: null } && breach.SessionId == sessionId;
    }

    extension(IQuerySession session)
    {
        /// <returns>The remote breach of the character session, also when it is over but nothing has ended it yet. There is one
        /// at most.</returns>
        public Task<HackingSessionDocument?> FindRemoteSessionAsync(Guid characterSessionId,
            CancellationToken cancellationToken) =>
            session.Query<HackingSessionDocument>()
                .Where(hacking => hacking.CharacterSessionId == characterSessionId)
                .FirstOrDefaultAsync(cancellationToken);

        /// <returns>When the live hacking session is over by itself; <see langword="null"/> when there is no such
        /// session.</returns>
        public async Task<DateTimeOffset?> FindHackingSessionEndAsync(Guid sessionId, CancellationToken cancellationToken) =>
            await session.LoadAsync<HackingSessionDocument>(sessionId, cancellationToken) is { } hacking
                ? hacking.OwnEnd(await session.LoadAsync<HackingContactDocument>(sessionId, cancellationToken)).AtUtc
                : null;
    }
}
