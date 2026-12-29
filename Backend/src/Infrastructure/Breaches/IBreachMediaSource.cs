using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A feature whose content shows pictures and videos inside a breach. Every registered one is asked.</summary>
public interface IBreachMediaSource
{
    /// <summary>Whether something open in the breach right now places the media.</summary>
    Task<bool> ShowsAsync(IQuerySession session, OpenBreach breach, Guid mediaId, CancellationToken cancellationToken);
}
