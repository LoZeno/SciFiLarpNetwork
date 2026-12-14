using JasperFx.Events;
using JasperFx.Events.Daemon;
using Marten;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Reports Degraded while an async projection holds a parked item: Marten 10 parks a stream whose projection code
/// throws, so that document stays at its last good state while the rest of the projection keeps moving.
/// </summary>
internal sealed class ParkedProjectionsHealthCheck(IDocumentStore documentStore) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var database = (IEventDatabase)documentStore.Storage.Database;
        var parked = await database.FetchParkedIdentitiesAsync(new ParkedIdentityQuery(), cancellationToken);
        return parked.Count == 0
            ? HealthCheckResult.Healthy("No projection is parked.")
            : HealthCheckResult.Degraded(ParkedDescription(parked));
    }

    private static string ParkedDescription(IEnumerable<ParkedIdentity> parked) =>
        "These projections have parked items that stay at their last good state until replayed or discarded: " +
        string.Join(", ", parked.Select(identity => identity.ProjectionName).Distinct().Order(StringComparer.Ordinal)) +
        ".";
}
