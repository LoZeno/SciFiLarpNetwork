using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.EventPrints;

/// <summary>Identifiers made from other identifiers, so the same inputs always give the same identifier.</summary>
public static class EventPrintIds
{
    private static readonly Guid PrintListNamespace = new("5b0e2f4c-6a0d-4d8e-9d3c-1f7a2b6e8c41");

    /// <summary>The stream of an event's print list.</summary>
    public static Guid PrintList(Guid eventId) => NameBasedIds.Create(PrintListNamespace, eventId.ToString("D"));

    /// <summary>The print of one part of one group in a print run, so sending the part again finds the same print.</summary>
    public static Guid Print(Guid runId, EventPrintGroup group, int part) =>
        NameBasedIds.Create(runId, FormattableString.Invariant($"{group}/{part}"));
}
