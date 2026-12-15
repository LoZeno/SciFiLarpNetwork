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
        var deadLetters = await session.Query<DeadLetterEvent>().ToListAsync(cancellationToken);
        return deadLetters.Count == 0
            ? HealthCheckResult.Healthy("No projection has skipped an event.")
            : HealthCheckResult.Degraded(SkippedDescription(deadLetters));
    }

    // The count and the newest time change with every new failure, so it stands out from dead letters left by an
    // earlier game or by Marten 9 that nobody has cleared yet.
    private static string SkippedDescription(IEnumerable<DeadLetterEvent> deadLetters) =>
        "These projections skipped an event that failed, so their read models miss it: " +
        string.Join(
            ", ",
            deadLetters
                .GroupBy(deadLetter => deadLetter.ProjectionName)
                .OrderBy(projection => projection.Key, StringComparer.Ordinal)
                .Select(ProjectionSummary)) +
        ".";

    private static string ProjectionSummary(IGrouping<string, DeadLetterEvent> projection) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{projection.Key} ({projection.Count()} skipped, newest {projection.Max(deadLetter => deadLetter.Timestamp).UtcDateTime:u})");
}
