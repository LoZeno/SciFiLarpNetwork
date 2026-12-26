using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.WorkbenchProducts;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts;

/// <summary>
/// In-memory workbench products that answer with the backend's Siren shapes, newest first. Pages hold two products, so
/// paging is easy to reach. Request ids are remembered, as the backend does.
/// </summary>
internal sealed class FakeWorkbenchProductApi : IManagementApiClient
{
    public const string ProductsHref = "/api/v1/workbench-products";
    public const string LiveHref = "/api/v1/workbench-products/live";
    private const int PageSize = 2;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HashSet<Guid> _doneRequests = [];
    private readonly HashSet<Guid> _closedRequests = [];
    private WorkbenchProductLiveHandlers? _handlers;

    public bool CanWrite { get; init; } = true;

    /// <summary>The products, newest first.</summary>
    public List<FakeWorkbenchProduct> Products { get; } = [];

    public List<Submission> Submissions { get; } = [];

    /// <summary>One-shot failures of the named action, before anything is done.</summary>
    public Dictionary<string, Exception> Failures { get; } = [];

    /// <summary>When set, every load fails with it.</summary>
    public Exception? LoadFailure { get; set; }

    /// <summary>Actions that are carried out once while their answer is lost.</summary>
    public HashSet<string> LostAnswers { get; } = [];

    public Exception? ListenFailure { get; init; }

    public string? ListeningTo { get; private set; }

    public FakeWorkbenchProduct Add(
        string name, string pickupCode = "ABC234", string state = "waiting", string subjectKind = "substance",
        string workbench = "biochemistryLab")
    {
        var product = new FakeWorkbenchProduct(name, pickupCode)
        {
            State = state,
            SubjectKind = subjectKind,
            Workbench = workbench,
            CopyId = state is "printed" or "handedOver" ? Guid.NewGuid() : null
        };
        Products.Insert(0, product);
        return product;
    }

    public Task AnnounceAsync() => _handlers?.OnProductsChanged() ?? Task.CompletedTask;

    public Task ReconnectAsync() => _handlers?.OnReconnected() ?? Task.CompletedTask;

    public Task LoseConnectionAsync(bool stillRetrying) => _handlers?.OnConnectionLost(stillRetrying) ?? Task.CompletedTask;

    /// <summary>The bodies sent with the named action, in order.</summary>
    public JsonElement[] Sent(string actionName) =>
    [
        .. Submissions.Where(submission => submission.ActionName == actionName)
            .Select(submission => JsonDocument.Parse(submission.Body!).RootElement)
    ];

    public Task<IAsyncDisposable> ListenForWorkbenchProductsAsync(
        string apiBaseUrl, string href, WorkbenchProductLiveHandlers handlers, CancellationToken cancellationToken = default)
    {
        if (ListenFailure is { } failure)
        {
            return Task.FromException<IAsyncDisposable>(failure);
        }

        ListeningTo = href;
        _handlers = handlers;
        return Task.FromResult<IAsyncDisposable>(new Listening(this));
    }

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        if (LoadFailure is { } failure)
        {
            return Task.FromException<SirenEntity>(failure);
        }

        var parts = href.Split('?');
        var query = parts.Length > 1
            ? parts[1].Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]))
            : [];
        return parts[0] == ProductsHref
            ? Task.FromResult(Collection(query))
            : Task.FromException<SirenEntity>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound));
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body?.GetRawText()));
        if (Failures.Remove(action.Name, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        var requestId = body!.Value.GetProperty("requestId").GetGuid();
        if (action.Name == "close-request")
        {
            _closedRequests.Add(requestId);
            if (LostAnswers.Remove(action.Name))
            {
                return Task.FromException<SirenEntity>(new HttpRequestException("The answer was lost."));
            }

            return Task.FromResult(new SirenEntity { Class = ["closed-request"], Properties = Json(new { succeeded = _doneRequests.Contains(requestId) }) });
        }

        if (_closedRequests.Contains(requestId) && !_doneRequests.Contains(requestId))
        {
            return Task.FromException<SirenEntity>(new ManagementApiException("errors.requestCancelled", HttpStatusCode.Conflict));
        }

        var product = Products.Single(candidate => action.Href.Contains(candidate.Id.ToString("D"), StringComparison.Ordinal));
        if (_doneRequests.Add(requestId))
        {
            product.State = action.Name == "cancel-product" ? "cancelled" : "handedOver";
        }

        return LostAnswers.Remove(action.Name)
            ? Task.FromException<SirenEntity>(new HttpRequestException("The answer was lost."))
            : Task.FromResult(new SirenEntity { Class = ["workbench-product"], Properties = Properties(product) });
    }

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body.GetRawText()));
        if (Failures.Remove(action.Name, out var failure))
        {
            return Task.FromException<byte[]>(failure);
        }

        if (action.Name == "print-products")
        {
            foreach (var id in body.GetProperty("productIds").EnumerateArray().Select(id => id.GetGuid()))
            {
                var product = Products.Single(candidate => candidate.Id == id);
                product.State = "printed";
                product.CopyId ??= Guid.NewGuid();
            }
        }

        return LostAnswers.Remove(action.Name)
            ? Task.FromException<byte[]>(new HttpRequestException("The answer was lost."))
            : Task.FromResult<byte[]>([0x25, 0x50, 0x44, 0x46]);
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no pictures."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [
                new SirenLink
                {
                    Rel = [SirenRelations.Navigation, SirenRelations.WorkbenchProducts], Href = ProductsHref, Title = "Workbench products"
                }
            ]));

    private SirenEntity Collection(Dictionary<string, string> query)
    {
        var all = query.GetValueOrDefault("all") == "true";
        var code = query.GetValueOrDefault("pickupCode");
        var page = query.TryGetValue("page", out var number) ? int.Parse(number, CultureInfo.InvariantCulture) : 1;
        var matching = Products.Where(product => code is null
            ? all || product.State == "waiting"
            : product.State is "waiting" or "printed" && product.PickupCode.Equals(code, StringComparison.OrdinalIgnoreCase)).ToArray();
        var pageCount = Math.Max(1, (matching.Length + PageSize - 1) / PageSize);
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = PageHref(page) },
            new() { Rel = [SirenRelations.LiveUpdates], Href = LiveHref }
        };
        if (page > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = PageHref(Math.Min(page - 1, pageCount)) });
        }

        if (page < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(page + 1) });
        }

        var actions = new List<SirenAction>
        {
            new()
            {
                Name = "filter-products",
                Href = ProductsHref,
                Method = "GET",
                Fields = [new SirenField { Name = "all" }, new SirenField { Name = "pickupCode" }]
            }
        };
        if (CanWrite)
        {
            actions.Add(Action("print-products", $"{ProductsHref}/print"));
            actions.Add(Action("close-request", $"{ProductsHref}/closed-requests"));
        }

        return new SirenEntity
        {
            Class = ["workbench-product-collection"],
            Properties = Json(new { pageNumber = page, pageCount, totalCount = matching.Length }),
            Entities =
            [
                .. matching.Skip((page - 1) * PageSize).Take(PageSize).Select(product => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = $"{ProductsHref}/{product.Id:D}",
                    Properties = Properties(product),
                    Actions = CanWrite ? [.. Actions(product)] : null
                })
            ],
            Links = links,
            Actions = actions
        };

        string PageHref(int target) =>
            $"{ProductsHref}?all={(all ? "true" : "false")}{(code is null ? "" : $"&pickupCode={code}")}&page={target}";
    }

    private static IEnumerable<SirenAction> Actions(FakeWorkbenchProduct product)
    {
        var href = $"{ProductsHref}/{product.Id:D}";
        if (product.State == "printed")
        {
            yield return Action("hand-over-product", $"{href}/hand-over");
        }

        if (product.State is "waiting" or "printed")
        {
            yield return Action("cancel-product", $"{href}/cancel");
        }

        if (product.CopyId is not null && product.State != "cancelled")
        {
            yield return Action("reprint-product-card", "/api/v1/substance-cards/reprint");
        }
    }

    private static SirenAction Action(string name, string href) =>
        new() { Name = name, Href = href, Method = "POST", Type = "application/json" };

    private static JsonElement Properties(FakeWorkbenchProduct product) => Json(new
    {
        productId = product.Id,
        madeAtUtc = new DateTimeOffset(2026, 12, 25, 18, 30, 0, TimeSpan.Zero),
        characterName = "Kira",
        workbench = product.Workbench,
        subjectKind = product.SubjectKind,
        productName = product.Name,
        pickupCode = product.PickupCode,
        state = product.State,
        copyId = product.CopyId
    });

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);

    private sealed class Listening(FakeWorkbenchProductApi api) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            api.ListeningTo = null;
            return ValueTask.CompletedTask;
        }
    }
}
