using System.Diagnostics.CodeAnalysis;
using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A breach can end between the request's check and its work, so the work asks again.</summary>
internal static class OpenBreachReads
{
    extension([NotNullWhen(true)] BreachDocument? document)
    {
        public bool IsStillOpen(OpenBreach breach) =>
            document is { EndedAtUtc: null } && document.BreachId == breach.BreachId;
    }

    extension(IQuerySession session)
    {
        /// <returns><see langword="null"/> when the breach has ended.</returns>
        public async Task<BreachDocument?> FindOpenBreachAsync(OpenBreach breach, CancellationToken cancellationToken)
        {
            var document = await session.LoadAsync<BreachDocument>(
                BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
            return document.IsStillOpen(breach) ? document : null;
        }
    }
}
