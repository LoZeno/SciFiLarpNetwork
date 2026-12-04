using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.EventPrints;

/// <summary>The limits of an event's print list and the group each subject prints in.</summary>
public static class EventPrintRules
{
    /// <summary>The most copies of one subject, the same as one catalog print.</summary>
    public const int MaxCopies = 50;

    /// <summary>The most cards one file holds, the same as one catalog print.</summary>
    public const int MaxCardsPerPart = 200;

    public static bool IsValidCopyCount(int copies) => copies is >= 1 and <= MaxCopies;

    /// <param name="role">The substance's role; ignored for other kinds.</param>
    public static EventPrintGroup GroupOf(CopySubjectKind kind, SubstanceRole role) =>
        kind switch
        {
            CopySubjectKind.Item => EventPrintGroup.Items,
            CopySubjectKind.Substance => role == SubstanceRole.Ingredient ? EventPrintGroup.Ingredients : EventPrintGroup.Substances,
            CopySubjectKind.Datapad => EventPrintGroup.Datapads,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a printable subject kind.")
        };

    public static CopySubjectKind KindOf(EventPrintGroup group) =>
        group switch
        {
            EventPrintGroup.Items => CopySubjectKind.Item,
            EventPrintGroup.Ingredients or EventPrintGroup.Substances => CopySubjectKind.Substance,
            EventPrintGroup.Datapads => CopySubjectKind.Datapad,
            _ => throw new ArgumentOutOfRangeException(nameof(group), group, "Not an event print group.")
        };

    /// <summary>
    /// Identifies what a group prints: its printable entries, in print order, with their copies. Any change to them, such
    /// as an added entry, a new count or an archived subject, gives another fingerprint, so a part can be pinned to the
    /// list the client saw.
    /// </summary>
    public static string Fingerprint(IEnumerable<(Guid SubjectId, int Copies)> printable)
    {
        var text = string.Join(';', printable.Select(line =>
            string.Create(CultureInfo.InvariantCulture, $"{line.SubjectId:N}:{line.Copies}")));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>
    /// Splits entries, already in print order, into parts of at most <see cref="MaxCardsPerPart"/> cards. The copies of
    /// one entry always stay in one part, so a part ends before an entry that would not fit.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<T>> SplitIntoParts<T>(IReadOnlyList<T> entries, Func<T, int> copies)
    {
        List<IReadOnlyList<T>> parts = [];
        List<T> part = [];
        var cards = 0;
        foreach (var entry in entries)
        {
            var count = copies(entry);
            if (part.Count > 0 && cards + count > MaxCardsPerPart)
            {
                parts.Add(part);
                part = [];
                cards = 0;
            }

            part.Add(entry);
            cards += count;
        }

        if (part.Count > 0)
        {
            parts.Add(part);
        }

        return parts;
    }
}
