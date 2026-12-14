using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Writes the anonymous readiness report. A check that throws gets its exception message as its description, which can
/// name database hosts, users or databases, so that description is replaced with a fixed text.
/// </summary>
internal static class ReadinessResponse
{
    private const string ThrownCheckDescription = "The check failed.";

    public static async Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            new
            {
                status = report.Status.ToString(),
                checks = report.Entries.ToDictionary(
                    entry => entry.Key,
                    entry => new { status = entry.Value.Status.ToString(), description = PublicDescription(entry.Value) })
            },
            cancellationToken: context.RequestAborted);
    }

    private static string? PublicDescription(HealthReportEntry entry) =>
        entry.Exception is not null && entry.Description == entry.Exception.Message
            ? ThrownCheckDescription
            : entry.Description;
}
