using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Events;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// Each product is its own stream, so of a print, a hand-over and a cancellation at the same moment only one commits; the
/// others run again and are refused by the state they then find.
/// </summary>
internal sealed class WorkbenchProductService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    TimeProvider timeProvider) : IWorkbenchProductService
{
    private const int Attempts = 5;

    public async Task<WorkbenchProductPage> GetProductsAsync(WorkbenchProductQuery query, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        IQueryable<WorkbenchProductDocument> products = session.Query<WorkbenchProductDocument>();
        if (!string.IsNullOrWhiteSpace(query.PickupCode))
        {
            // No product has an empty code, so text that is not written like a code finds nothing.
            var code = PickupCodes.Normalize(query.PickupCode) ?? string.Empty;
            products = products.Where(product => product.OpenPickupCode == code);
        }
        else if (!query.IncludeAll)
        {
            products = products.Where(product => product.State == WorkbenchProductState.Waiting);
        }

        var page = await products
            .OrderByDescending(product => product.MadeAtUtc)
            .ThenBy(product => product.Id)
            .ToExistingPageAsync(query.PageNumber, WorkbenchProductQuery.PageSize, cancellationToken);
        return new WorkbenchProductPage(
            await SummarizeAsync(session, [.. page], cancellationToken),
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<WorkbenchProductSummary?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await FindSummaryAsync(session, productId, cancellationToken);
    }

    public async Task<CopySubjectKind?> FindKindAsync(IReadOnlyList<Guid> productIds, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var kinds = (await session.LoadManyAsync<WorkbenchProductDocument>(cancellationToken, [.. productIds.Distinct()]))
            .ToDictionary(product => product.Id, product => product.SubjectKind);
        return productIds.Where(kinds.ContainsKey).Select(id => (CopySubjectKind?)kinds[id]).FirstOrDefault();
    }

    public Task<WorkbenchProductResult> HandOverAsync(Guid administratorId, Guid requestId, Guid productId, string? pickupCode,
        CancellationToken cancellationToken = default)
    {
        var code = PickupCodes.Normalize(pickupCode);
        return ChangeAsync(administratorId, WorkbenchProductAction.HandOver, requestId, productId, code,
            (_, stream, product) =>
            {
                var refusal = product.State switch
                {
                    WorkbenchProductState.Waiting => WorkbenchProductOutcome.NotPrinted,
                    WorkbenchProductState.Printed when code != product.PickupCode => WorkbenchProductOutcome.WrongPickupCode,
                    WorkbenchProductState.Printed => WorkbenchProductOutcome.Succeeded,
                    _ => RefusalOfClosed(product.State)
                };
                if (refusal == WorkbenchProductOutcome.Succeeded)
                {
                    stream.AppendOne(new WorkbenchProductHandedOver(productId, timeProvider.GetUtcNow()));
                }

                return Task.FromResult(refusal);
            },
            cancellationToken);
    }

    public Task<WorkbenchProductResult> CancelAsync(Guid administratorId, Guid requestId, Guid productId, bool sawPrinted,
        CancellationToken cancellationToken = default) =>
        ChangeAsync(administratorId, WorkbenchProductAction.Cancel, requestId, productId, sawPrinted,
            async (session, stream, product) =>
            {
                if (product.State is not (WorkbenchProductState.Waiting or WorkbenchProductState.Printed))
                {
                    return RefusalOfClosed(product.State);
                }

                if (product.State == WorkbenchProductState.Printed && !sawPrinted)
                {
                    return WorkbenchProductOutcome.AlreadyPrinted;
                }

                var now = timeProvider.GetUtcNow();
                stream.AppendOne(new WorkbenchProductCancelled(productId, now));
                if (product.CopyId is { } copyId)
                {
                    await DeactivateAsync(session, copyId, now, cancellationToken);
                }

                return WorkbenchProductOutcome.Succeeded;
            },
            cancellationToken);

    public async Task<bool> CloseRequestAsync(Guid administratorId, WorkbenchProductAction action, Guid requestId,
        CancellationToken cancellationToken = default) =>
        await requests.CloseAsync(administratorId, ActionName(action), requestId, cancellationToken) is not null;

    /// <param name="content">What the request says besides the product, so the same id with anything else is told apart.</param>
    /// <param name="change">Checks the change against the current product and adds it to the session, or refuses it.</param>
    private async Task<WorkbenchProductResult> ChangeAsync<TContent>(
        Guid administratorId,
        WorkbenchProductAction action,
        Guid requestId,
        Guid productId,
        TContent content,
        Func<IDocumentSession, IEventStream<WorkbenchProductDocument>, WorkbenchProductDocument, Task<WorkbenchProductOutcome>> change,
        CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return Refused(WorkbenchProductOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(administratorId, ActionName(action), requestId, new { productId, content });
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            await using var session = sessions.OpenSession();
            if (await FindRepeatedAsync(session, request, cancellationToken) is { } repeated)
            {
                return repeated;
            }

            var stream = await session.Events.FetchForWriting<WorkbenchProductDocument>(productId, cancellationToken);
            if (stream.Aggregate is not { } product)
            {
                return Refused(WorkbenchProductOutcome.NotFound);
            }

            var outcome = await change(session, stream, product);
            if (outcome != WorkbenchProductOutcome.Succeeded)
            {
                // Another copy of this request may have made the change after its id was looked up.
                return await FindRepeatedAsync(session, request, cancellationToken) ?? Refused(outcome);
            }

            requests.SaveResult(session, request, new SavedClientRequest(productId, product.Version + 1));
            if (await TrySaveAsync(session, cancellationToken))
            {
                return await ReadAsync(productId, CancellationToken.None);
            }
        }

        return Refused(WorkbenchProductOutcome.ConcurrentChange);
    }

    /// <summary>A card that is already deactivated stays so.</summary>
    private static async Task DeactivateAsync(IDocumentSession session, Guid copyId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var card = await session.Events.FetchForWriting<CopyDocument>(copyId, cancellationToken);
        card.AlwaysEnforceConsistency = true;
        if (card.Aggregate is { IsActive: true } copy)
        {
            card.AppendOne(new CopyDeactivated(copyId, copy.Kind, copy.SubjectId, now));
        }
    }

    /// <returns>The answer to a request id used before, or <see langword="null"/> when it is new.</returns>
    private async Task<WorkbenchProductResult?> FindRepeatedAsync(IQuerySession session, ClientRequest request,
        CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated when first is not null => await ReadAsync(first.RecordId, cancellationToken),
            ClientRequestMatch.Cancelled => Refused(WorkbenchProductOutcome.RequestCancelled),
            _ => Refused(WorkbenchProductOutcome.RequestIdInUse)
        };
    }

    private async Task<WorkbenchProductResult> ReadAsync(Guid productId, CancellationToken cancellationToken)
    {
        await using var session = sessions.QuerySession();
        return new WorkbenchProductResult(
            WorkbenchProductOutcome.Succeeded, await FindSummaryAsync(session, productId, cancellationToken));
    }

    private static async Task<WorkbenchProductSummary?> FindSummaryAsync(IQuerySession session, Guid productId,
        CancellationToken cancellationToken) =>
        await session.LoadAsync<WorkbenchProductDocument>(productId, cancellationToken) is { } product
            ? (await SummarizeAsync(session, [product], cancellationToken))[0]
            : null;

    private static async Task<IReadOnlyList<WorkbenchProductSummary>> SummarizeAsync(IQuerySession session,
        IReadOnlyList<WorkbenchProductDocument> products, CancellationToken cancellationToken)
    {
        if (products.Count == 0)
        {
            return [];
        }

        var characters = (await session.LoadManyAsync<CharacterDocument>(
                cancellationToken, [.. products.Select(product => product.CharacterId).Distinct()]))
            .ToDictionary(character => character.Id, character => character.Name);
        var names = await session.LoadProductNamesAsync(products, cancellationToken);
        return
        [
            .. products.Select(product => new WorkbenchProductSummary(
                product.Id, product.MadeAtUtc, product.CharacterId, characters[product.CharacterId], product.Workbench,
                product.SubjectKind, product.SubjectId, names[product.SubjectId], product.PickupCode, product.State,
                product.CopyId))
        ];
    }

    private static WorkbenchProductOutcome RefusalOfClosed(WorkbenchProductState state) =>
        state == WorkbenchProductState.HandedOver ? WorkbenchProductOutcome.AlreadyHandedOver : WorkbenchProductOutcome.Cancelled;

    /// <returns>
    /// <see langword="false"/> when another change of the product or its card, or another copy of this request, was saved
    /// first.
    /// </returns>
    private static async Task<bool> TrySaveAsync(IDocumentSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ExistingStreamIdCollisionException or DocumentAlreadyExistsException)
        {
            return false;
        }
    }

    private static string ActionName(WorkbenchProductAction action) =>
        action switch
        {
            WorkbenchProductAction.HandOver => "workbench-product/hand-over",
            WorkbenchProductAction.Cancel => "workbench-product/cancel",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not a product action.")
        };

    private static WorkbenchProductResult Refused(WorkbenchProductOutcome outcome) => new(outcome, null);
}
