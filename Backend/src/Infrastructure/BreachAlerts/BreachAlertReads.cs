using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

/// <summary>A character reaches only their own alerts, of the network they are signed in to and of its current event.</summary>
internal static class BreachAlertReads
{
    extension(IQuerySession session)
    {
        /// <param name="characterSessionId">The character session; one that has ended reaches no alert, and neither does a
        /// hacking session.</param>
        public async Task<IReadOnlyList<BreachAlertDocument>> FindReachableAlertsAsync(Guid characterSessionId,
            CancellationToken cancellationToken)
        {
            if (await session.LoadAsync<CharacterSessionDocument>(characterSessionId, cancellationToken) is not { } signedIn)
            {
                return [];
            }

            return await session.Query<BreachAlertDocument>()
                .Where(alert => alert.DefenderId == signedIn.CharacterId
                                && alert.NetworkId == signedIn.NetworkId
                                && alert.EventId == signedIn.EventId)
                .OrderByDescending(alert => alert.RaisedAtUtc)
                .ToListAsync(cancellationToken);
        }
    }
}
