using JasperFx;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

/// <summary>
/// How long a hacker was inside a network on one game day, across all their breaches of it. It changes with every request, so it
/// is a document of its own and not an event, and it is stored so that a restart forgets nothing.
/// </summary>
public sealed class HackerDayTimeDocument : IRevisioned
{
    /// <summary>See <c>BreachAlertIds.HackerDay</c>.</summary>
    public Guid Id { get; set; }

    public TimeSpan Inside { get; set; }

    /// <summary>Raised with every change, so that two requests at the same moment cannot both add the same time.</summary>
    public int Version { get; set; }
}
