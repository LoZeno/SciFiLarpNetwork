using System.Globalization;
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
        var failures = await session.Query<DeadLetterEvent>()
            .GroupBy(deadLetter => deadLetter.ProjectionName)
            .Select(projection => new
            {
                Projection = projection.Key,
                Skipped = projection.Count(),
                Newest = projection.Max(deadLetter => deadLetter.Timestamp)
            })
            .ToListAsync(cancellationToken);
        return failures.Count == 0
            ? HealthCheckResult.Healthy("No projection has skipped an event.")
            : HealthCheckResult.Degraded(SkippedDescription(failures
                .OrderBy(failure => failure.Projection, StringComparer.Ordinal)
                .Select(failure => ProjectionSummary(failure.Projection, failure.Skipped, failure.Newest))));
    }

    private static string SkippedDescription(IEnumerable<string> projectionSummaries) =>
        $"These projections skipped an event that failed, so their read models miss it: {string.Join(", ", projectionSummaries)}.";

    // The count and the newest time change with every new failure, so it stands out from dead letters left by an
    // earlier game or by Marten 9 that nobody has cleared yet.
    private static string ProjectionSummary(string projection, int skipped, DateTimeOffset newest) =>
        string.Create(CultureInfo.InvariantCulture, $"{projection} ({skipped} skipped, newest {newest.UtcDateTime:u})");
}
