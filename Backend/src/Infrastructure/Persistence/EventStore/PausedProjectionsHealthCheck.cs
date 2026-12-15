using Marten;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Reports Degraded while a projection or subscription is paused by a failure. Anyone can read readiness, so it names
/// only the shard and the failure category, never the error text, which can quote event data.
/// </summary>
internal sealed class PausedProjectionsHealthCheck(IDocumentStore documentStore) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var shards = await documentStore.Storage.Database.AllProjectionProgress(cancellationToken);
        string[] paused =
        [
            .. shards
                .Where(shard => shard.Failure is not null)
                .OrderBy(shard => shard.ShardName, StringComparer.Ordinal)
                .Select(shard => $"{shard.ShardName} ({shard.Failure!.Category})")
        ];
        return paused.Length == 0
            ? HealthCheckResult.Healthy("No projection or subscription is paused.")
            : HealthCheckResult.Degraded(
                $"These projections or subscriptions are paused: {string.Join(", ", paused)}.");
    }
}
