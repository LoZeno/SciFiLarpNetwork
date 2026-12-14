using JasperFx.Events.Daemon;
using Marten;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Reports Degraded once an async projection has skipped an event: the daemon records each skipped event as a
/// <see cref="DeadLetterEvent"/>, and that projection's documents no longer reflect it.
/// </summary>
internal sealed class ProjectionFailuresHealthCheck(IDocumentStore documentStore) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await using var session = documentStore.QuerySession();
        var projections = await session.Query<DeadLetterEvent>()
            .Select(deadLetter => deadLetter.ProjectionName)
            .Distinct()
            .ToListAsync(cancellationToken);
        return projections.Count == 0
            ? HealthCheckResult.Healthy("No projection has skipped an event.")
            : HealthCheckResult.Degraded(SkippedDescription(projections));
    }

    private static string SkippedDescription(IEnumerable<string> projections) =>
        "These projections skipped an event that failed, so their read models miss it: " +
        string.Join(", ", projections.Order(StringComparer.Ordinal)) +
        ".";
}
