using SciFiLarpNetwork.Backend.Application.Copies;
using Marten;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

/// <summary>Item cards, printed by the shared <see cref="CopyPrinter{TSubject,TRefusal}"/>; an archived item cannot be printed.</summary>
internal sealed class ItemPrintService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IItemPrintService
{
    private static readonly PrintRules<ItemDocument, ItemOutcome> Rules = new(
        CopySubjectKind.Item,
        IItemPrintService.MaxCards,
        IItemPrintService.MaxCopiesPerItem,
        IItemPrintService.SampleQrCode,
        item => item.Id,
        RefuseNew: items => items.Any(item => item.IsArchived) ? ItemOutcome.ItemArchived : null,
        RefuseExisting: _ => null);

    private readonly CopyPrinter<ItemDocument, ItemOutcome> printer = new(sessions, timeProvider, Rules);

    /// <remarks>Once the print is saved, a cancelled card build must not look like a failed print.</remarks>
    public async Task<ItemResult<ItemCardSet>> PrintAsync(Guid printId, IReadOnlyList<Guid> itemIds, int copiesPerItem,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PrintAsync(printId, itemIds, copiesPerItem, cancellationToken), CancellationToken.None);

    public async Task<ItemResult<ItemCardSet>> ReprintAsync(IReadOnlyList<Guid> copyIds, CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.ReprintAsync(copyIds, cancellationToken), cancellationToken);

    public async Task<ItemResult<ItemCardSet>> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.ReprintPrintAsync(printId, cancellationToken), cancellationToken);

    /// <remarks>Once the print is saved, a cancelled card build must not look like a failed print.</remarks>
    public async Task<ItemResult<ItemCardSet>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PrintLinesAsync(printId, lines, larpEventId, cancellationToken), CancellationToken.None);

    /// <remarks>Once the print is saved, a cancelled card build must not look like a failed print.</remarks>
    public async Task<ItemResult<ItemCardSet>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PrintProductsAsync(printId, productIds, null, cancellationToken), CancellationToken.None);

    public async Task<ItemResult<ItemCardSet>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PreviewLinesAsync(lines, cancellationToken), cancellationToken);

    public async Task<ItemResult<ItemCardSet>> PreviewAsync(IReadOnlyList<Guid> itemIds, int copiesPerItem,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PreviewAsync(itemIds, copiesPerItem, cancellationToken), cancellationToken);

    private async Task<ItemResult<ItemCardSet>> ToResultAsync(PrintOutcome<ItemDocument, ItemOutcome> outcome,
        CancellationToken cancellationToken)
    {
        if (outcome.Cards is not { } cards)
        {
            return outcome.Refusal is { } refusal
                ? ItemResult<ItemCardSet>.Failure(refusal)
                : ItemResult<ItemCardSet>.Unknown(outcome.Failure!.Value.ToItemOutcome(), outcome.UnknownIds);
        }

        var types = await TypeNamesAsync(cards.Select(card => card.Subject), cancellationToken);
        return ItemResult<ItemCardSet>.Success(new ItemCardSet([.. cards.Select(card => ToCard(card.Subject, types, card.QrCode))]));
    }

    private async Task<IReadOnlyDictionary<Guid, string>> TypeNamesAsync(IEnumerable<ItemDocument> items,
        CancellationToken cancellationToken)
    {
        Guid[] typeIds = [.. items.Select(item => item.ItemTypeId).Distinct()];
        if (typeIds.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        await using var query = sessions.QuerySession();
        return (await query.LoadManyAsync<ItemTypeDocument>(cancellationToken, typeIds)).ToDictionary(type => type.Id, type => type.Name);
    }

    private static ItemCard ToCard(ItemDocument item, IReadOnlyDictionary<Guid, string> types, string qrCode) =>
        new(
            types.GetValueOrDefault(item.ItemTypeId, string.Empty),
            item.Name,
            qrCode,
            item.Description,
            item.Effect,
            item.Charges,
            item.ExpiresOn,
            item.IsArchived);
}
