using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints;

/// <summary>Sorts a print list's entries into their groups, in name order.</summary>
internal static class EventPrintGroups
{
    /// <summary>
    /// The entries of <paramref name="group"/> with their subjects, in name order. An entry whose subject no longer
    /// exists is left out; catalogs never delete subjects, so this only guards against a broken store.
    /// </summary>
    public static IReadOnlyList<(EventPrintListEntry Entry, EventPrintSubject Subject)> Of(
        EventPrintGroup group,
        IEnumerable<EventPrintListEntry> entries,
        IReadOnlyDictionary<(CopySubjectKind Kind, Guid Id), EventPrintSubject> subjects) =>
        [
            .. entries
                .Select(entry => (Entry: entry, Subject: subjects.GetValueOrDefault((entry.Kind, entry.SubjectId))))
                .Where(owned => owned.Subject?.Group == group)
                .Select(owned => (owned.Entry, Subject: owned.Subject!))
                .OrderBy(owned => owned.Subject.NormalizedName, StringComparer.Ordinal)
                .ThenBy(owned => owned.Subject.Id)
        ];

    /// <summary>The entries a print makes cards for, split into parts of at most 200 cards.</summary>
    public static IReadOnlyList<IReadOnlyList<EventPrintListEntry>> PrintableParts(
        IReadOnlyList<(EventPrintListEntry Entry, EventPrintSubject Subject)> group) =>
        EventPrintRules.SplitIntoParts(Printable(group), entry => entry.Copies);

    public static string Fingerprint(IReadOnlyList<(EventPrintListEntry Entry, EventPrintSubject Subject)> group) =>
        EventPrintRules.Fingerprint(Printable(group).Select(entry => (entry.SubjectId, entry.Copies)));

    private static IReadOnlyList<EventPrintListEntry> Printable(
        IReadOnlyList<(EventPrintListEntry Entry, EventPrintSubject Subject)> group) =>
        [.. group.Where(owned => !owned.Subject.IsArchived).Select(owned => owned.Entry)];
}
