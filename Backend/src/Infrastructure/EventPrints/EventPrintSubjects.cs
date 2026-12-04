using Marten;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints;

/// <summary>Reads the catalog subjects of print list entries.</summary>
internal static class EventPrintSubjects
{
    /// <summary>One subject, or <see langword="null"/> when its catalog has no subject with this identifier.</summary>
    public static async Task<EventPrintSubject?> LoadAsync(IQuerySession session, CopySubjectKind kind, Guid subjectId,
        CancellationToken cancellationToken) =>
        (await LoadAsync(session, [new EventPrintListEntry(kind, subjectId, 0)], cancellationToken))
        .GetValueOrDefault((kind, subjectId));

    public static async Task<IReadOnlyDictionary<(CopySubjectKind Kind, Guid Id), EventPrintSubject>> LoadAsync(
        IQuerySession session,
        IReadOnlyCollection<EventPrintListEntry> entries,
        CancellationToken cancellationToken)
    {
        var subjects = new Dictionary<(CopySubjectKind, Guid), EventPrintSubject>();
        foreach (var subject in await ItemsAsync(session, IdsOf(entries, CopySubjectKind.Item), cancellationToken))
        {
            subjects[(CopySubjectKind.Item, subject.Id)] = subject;
        }

        foreach (var subject in await SubstancesAsync(session, IdsOf(entries, CopySubjectKind.Substance), cancellationToken))
        {
            subjects[(CopySubjectKind.Substance, subject.Id)] = subject;
        }

        foreach (var subject in await DatapadsAsync(session, IdsOf(entries, CopySubjectKind.Datapad), cancellationToken))
        {
            subjects[(CopySubjectKind.Datapad, subject.Id)] = subject;
        }

        return subjects;
    }

    private static Guid[] IdsOf(IEnumerable<EventPrintListEntry> entries, CopySubjectKind kind) =>
        [.. entries.Where(entry => entry.Kind == kind).Select(entry => entry.SubjectId).Distinct()];

    private static async Task<IEnumerable<EventPrintSubject>> ItemsAsync(IQuerySession session, Guid[] ids,
        CancellationToken cancellationToken)
    {
        if (ids.Length == 0)
        {
            return [];
        }

        var items = await session.LoadManyAsync<ItemDocument>(cancellationToken, ids);
        var types = await TypeNamesAsync<ItemTypeDocument>(session, [.. items.Select(item => item.ItemTypeId)],
            type => type.Id, type => type.Name, cancellationToken);
        return items.Select(item => new EventPrintSubject(item.Id, EventPrintGroup.Items, item.Name, item.NormalizedName,
            types.GetValueOrDefault(item.ItemTypeId, string.Empty), item.IsArchived));
    }

    private static async Task<IEnumerable<EventPrintSubject>> SubstancesAsync(IQuerySession session, Guid[] ids,
        CancellationToken cancellationToken)
    {
        if (ids.Length == 0)
        {
            return [];
        }

        var substances = await session.LoadManyAsync<SubstanceDocument>(cancellationToken, ids);
        var types = await TypeNamesAsync<SubstanceTypeDocument>(session, [.. substances.Select(substance => substance.SubstanceTypeId)],
            type => type.Id, type => type.Name, cancellationToken);
        return substances.Select(substance => new EventPrintSubject(substance.Id,
            EventPrintRules.GroupOf(CopySubjectKind.Substance, substance.Role), substance.Name, substance.NormalizedName,
            types.GetValueOrDefault(substance.SubstanceTypeId, string.Empty), substance.IsArchived));
    }

    private static async Task<IEnumerable<EventPrintSubject>> DatapadsAsync(IQuerySession session, Guid[] ids,
        CancellationToken cancellationToken) =>
        ids.Length == 0
            ? []
            : (await session.LoadManyAsync<DatapadDocument>(cancellationToken, ids)).Select(datapad => new EventPrintSubject(
                datapad.Id, EventPrintGroup.Datapads, datapad.Name, datapad.NormalizedName, datapad.AccessCode, datapad.IsArchived));

    private static async Task<IReadOnlyDictionary<Guid, string>> TypeNamesAsync<TType>(IQuerySession session, Guid[] typeIds,
        Func<TType, Guid> id, Func<TType, string> name, CancellationToken cancellationToken)
        where TType : notnull
    {
        Guid[] distinct = [.. typeIds.Distinct()];
        return distinct.Length == 0
            ? new Dictionary<Guid, string>()
            : (await session.LoadManyAsync<TType>(cancellationToken, distinct)).ToDictionary(id, name);
    }
}
