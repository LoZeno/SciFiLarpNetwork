using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <summary>
/// Builds the Siren representations of workbench products for game masters. Write actions are advertised only when
/// <paramref name="canWrite"/> is set and the product's state allows them; the server still checks every request.
/// </summary>
internal sealed class WorkbenchProductResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    private string ProductsPath => $"{pathBase}/api/v1/workbench-products";

    private string ProductPath(Guid productId) => $"{ProductsPath}/{productId:D}";

    public SirenEntity<WorkbenchProductCollectionProperties> Products(WorkbenchProductPage page, WorkbenchProductQuery query) =>
        new()
        {
            Class = ["workbench-product-collection"],
            Properties = new WorkbenchProductCollectionProperties(
                text.GetLocalizedText("api.workbenchProducts"),
                text.GetLocalizedText("api.workbenchProductsDescription"),
                query.IncludeAll,
                TrimmedCode(query),
                page.PageNumber,
                page.PageCount,
                page.TotalCount),
            Entities =
            [
                .. page.Products.Select(product => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["workbench-product"],
                    Href = ProductPath(product.ProductId),
                    Properties = SirenJson.ToElement(product),
                    Actions = Actions(product)
                })
            ],
            Links = PageLinks(page, query),
            Actions =
            [
                new SirenAction
                {
                    Name = "filter-products",
                    Href = ProductsPath,
                    Method = "GET",
                    Title = text.GetLocalizedText("workbenchProducts.showAll"),
                    Fields =
                    [
                        Field("all", "checkbox", "workbenchProducts.showAll", query.IncludeAll),
                        Field("pickupCode", "search", "workbenchProducts.pickupCode", TrimmedCode(query))
                    ]
                },
                .. canWrite
                    ? (SirenAction[])
                    [
                        Action("print-products", $"{ProductsPath}/print", "workbenchProducts.printCards",
                            Field("printId", "hidden", "workbenchProducts.printCards", (Guid?)null),
                            Field("productIds", "hidden", "workbenchProducts.product", Array.Empty<Guid>())),
                        Action("close-request", $"{ProductsPath}/closed-requests", "workbenchProducts.close",
                            Field("requestId", "hidden", "workbenchProducts.close", (Guid?)null),
                            Field("action", "hidden", "workbenchProducts.close", (WorkbenchProductAction?)null))
                    ]
                    : []
            ]
        };

    public SirenEntity<WorkbenchProductSummary> Product(WorkbenchProductSummary product) =>
        new()
        {
            Class = ["workbench-product"],
            Properties = product,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ProductPath(product.ProductId) },
                new SirenLink { Rel = ["collection"], Href = ProductsPath }
            ],
            Actions = Actions(product)
        };

    public SirenEntity<ClosedWorkbenchProductRequestProperties> ClosedRequest(bool succeeded) =>
        new()
        {
            Class = ["closed-workbench-product-request"],
            Properties = new ClosedWorkbenchProductRequestProperties(succeeded),
            Links = [new SirenLink { Rel = ["collection"], Href = ProductsPath }]
        };

    private SirenAction[]? Actions(WorkbenchProductSummary product)
    {
        if (!canWrite)
        {
            return null;
        }

        var path = ProductPath(product.ProductId);
        var actions = new List<SirenAction>();
        if (product.State == WorkbenchProductState.Printed)
        {
            actions.Add(Action("hand-over-product", $"{path}/hand-over", "workbenchProducts.handOver",
                Field("requestId", "hidden", "workbenchProducts.handOver", (Guid?)null),
                Field("pickupCode", "text", "workbenchProducts.pickupCode", (string?)null)));
        }

        if (product.State is WorkbenchProductState.Waiting or WorkbenchProductState.Printed)
        {
            actions.Add(Action("cancel-product", $"{path}/cancel", "workbenchProducts.cancel",
                Field("requestId", "hidden", "workbenchProducts.cancel", (Guid?)null),
                Field("sawPrinted", "hidden", "workbenchProducts.state", product.State == WorkbenchProductState.Printed)));
        }

        if (product is { CopyId: { } copyId, State: not WorkbenchProductState.Cancelled })
        {
            actions.Add(Action("reprint-product-card", ReprintPath(product.CardKind), "workbenchProducts.reprint",
                Field<Guid[]>("copyIds", "hidden", "workbenchProducts.reprint", [copyId])));
        }

        return [.. actions];
    }

    private string ReprintPath(CopySubjectKind cardKind)
    {
        var cards = cardKind switch
        {
            CopySubjectKind.Item => "item-cards",
            CopySubjectKind.Substance => "substance-cards",
            CopySubjectKind.Datapad => "datapad-cards",
            _ => throw new ArgumentOutOfRangeException(nameof(cardKind), cardKind, "No product prints on this kind of card.")
        };
        return $"{pathBase}/api/v1/{cards}/reprint";
    }

    private SirenLink[] PageLinks(WorkbenchProductPage page, WorkbenchProductQuery query)
    {
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = PageHref(query with { PageNumber = page.PageNumber }) },
            new() { Rel = [SirenRelations.First], Href = PageHref(query with { PageNumber = 1 }) },
            new() { Rel = [SirenRelations.Last], Href = PageHref(query with { PageNumber = page.PageCount }) },
            new() { Rel = [SirenRelations.LiveUpdates], Href = $"{pathBase}{WorkbenchProductHub.Path}" }
        };
        if (page.PageNumber > 1)
        {
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Previous],
                Href = PageHref(query with { PageNumber = page.PageNumber - 1 })
            });
        }

        if (page.PageNumber < page.PageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query with { PageNumber = page.PageNumber + 1 }) });
        }

        return [.. links];
    }

    private string PageHref(WorkbenchProductQuery query)
    {
        var code = TrimmedCode(query) is { } text ? $"&pickupCode={Uri.EscapeDataString(text)}" : "";
        return $"{ProductsPath}?all={(query.IncludeAll ? "true" : "false")}{code}&page={query.PageNumber}";
    }

    private static string? TrimmedCode(WorkbenchProductQuery query) =>
        string.IsNullOrWhiteSpace(query.PickupCode) ? null : query.PickupCode.Trim();

    private SirenAction Action(string name, string href, string titleKey, params SirenField[] fields) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
