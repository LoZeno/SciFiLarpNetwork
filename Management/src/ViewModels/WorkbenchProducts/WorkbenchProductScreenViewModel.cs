using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Api.WorkbenchProducts;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

/// <summary>
/// The products characters made at the workbenches: a paged list of the waiting ones, of all, or of the one with a
/// pickup code, and the actions the API offers for the selected ones: print cards, hand over, cancel and reprint. While
/// the screen is open it listens to live updates and reloads the page shown.
/// </summary>
public sealed class WorkbenchProductScreenViewModel : ScreenViewModel, IDisposable
{
    private const string HandOverAction = "handOver";
    private const string CancelAction = "cancel";
    private const string PdfMediaType = "application/pdf";
    private const string CardsFileName = "workbench-product-cards.pdf";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IWorkbenchProductDialogService _dialogs;
    private readonly string _productsHref;
    private readonly ScreenLiveUpdates _liveUpdates;
    private readonly AsyncCommand _firstPageCommand;
    private readonly AsyncCommand _relabelCommand;
    private readonly AsyncCommand _liveReloadCommand;

    /// <summary>Hand-overs and cancellations that got no answer, by product.</summary>
    private readonly Dictionary<Guid, UnansweredRequest> _unansweredRequests = [];

    private (Guid PrintId, Guid[] ProductIds)? _unansweredPrint;
    private SirenEntity? _products;
    private WorkbenchProductCollectionProperties? _page;
    private bool _showAll;
    private string _pickupCodeText = string.Empty;
    private string? _searchedCode;
    private int _droppedCount;
    private int _loadGeneration;

    public WorkbenchProductScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IWorkbenchProductDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string productsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _productsHref = productsHref;
        _firstPageCommand = Command(() => LoadPageAsync(null, keepSelection: false), () => true);
        _relabelCommand = Command(() => LoadPageAsync(ShownHref, keepSelection: true), () => true);
        _liveReloadCommand = new AsyncCommand(ReloadShownPageAsync, HandleUnexpectedFailure);
        _liveUpdates = new ScreenLiveUpdates("messages.liveUpdatesInterrupted", "workbenchProducts.liveUpdatesUnavailable",
            NotifyLiveUpdatesNoteChanged, () => _liveReloadCommand.Execute(null));
        PreviousPageCommand = PageCommand(SirenRelations.Previous);
        NextPageCommand = PageCommand(SirenRelations.Next);
        ReloadCommand = new AsyncCommand(ReloadAsync, HandleUnexpectedFailure, () => !IsBusy);
        FindByCodeCommand = Command(FindByCodeAsync, () => !IsBusy);
        PrintCommand = Command(PrintAsync, CanPrint);
        ReprintCommand = Command(ReprintAsync, () => !IsBusy && ReprintAction() is not null);
        HandOverCommand = Command(HandOverAsync, () => CanActOnOne("hand-over-product"));
        CancelProductCommand = Command(CancelProductAsync, () => CanActOnOne("cancel-product"));
        SelectedProducts.CollectionChanged += (_, _) => NotifyCommandsChanged();
    }

    public AsyncCommand PreviousPageCommand { get; }

    public AsyncCommand NextPageCommand { get; }

    /// <summary>Loads the page shown again, for when live updates are not available.</summary>
    public AsyncCommand ReloadCommand { get; }

    /// <summary>Finds the waiting or printed product with the typed code; an empty code shows the list again.</summary>
    public AsyncCommand FindByCodeCommand { get; }

    public AsyncCommand PrintCommand { get; }

    public AsyncCommand ReprintCommand { get; }

    public AsyncCommand HandOverCommand { get; }

    public AsyncCommand CancelProductCommand { get; }

    public ObservableCollection<WorkbenchProductListItem> Products { get; } = [];

    /// <summary>The products the actions work on, kept in step with the list's selection.</summary>
    public ObservableCollection<WorkbenchProductListItem> SelectedProducts { get; } = [];

    /// <summary>Whether every product is listed, not only the waiting ones. Switching it ends a search by code.</summary>
    public bool ShowAll
    {
        get => _showAll;
        set
        {
            if (_showAll == value)
            {
                return;
            }

            _showAll = value;
            _searchedCode = null;
            PickupCodeText = string.Empty;
            OnPropertyChanged();
            _firstPageCommand.Execute(null);
        }
    }

    public string PickupCodeText
    {
        get => _pickupCodeText;
        set
        {
            if (_pickupCodeText == value)
            {
                return;
            }

            _pickupCodeText = value;
            OnPropertyChanged();
        }
    }

    public string PageText { get; private set; } = string.Empty;

    /// <summary>Why the list may be out of date: live updates are missing or a live reload failed. It has its own line, so no action hides it.</summary>
    public string? LiveUpdatesNote => DescribeNote(_liveUpdates);

    public bool HasLiveUpdatesNote => LiveUpdatesNote is not null;

    /// <summary>How many selected products a live reload dropped, until the user's next load or action.</summary>
    public string? SelectionNote => _droppedCount > 0 ? TranslatePlural("workbenchProducts.dropped", _droppedCount) : null;

    public bool HasSelectionNote => _droppedCount > 0;

    public string? Placeholder => _page is null || Products.Count > 0
        ? null
        : Translate(_searchedCode is not null ? "workbenchProducts.noneWithCode"
            : ShowAll ? "workbenchProducts.noneMade"
            : "workbenchProducts.noneWaiting");

    public bool HasPlaceholder => Placeholder is not null;

    public string Heading => Translate("api.workbenchProducts");

    public string ShowAllLabel => Translate("workbenchProducts.showAll");

    public string FindByCodeLabel => Translate("workbenchProducts.findByCode");

    public string MadeAtLabel => Translate("workbenchProducts.madeAt");

    public string CharacterLabel => Translate("workbenchProducts.character");

    public string WorkbenchLabel => Translate("workbenchProducts.workbench");

    public string KindLabel => Translate("eventPrints.kind");

    public string ProductLabel => Translate("workbenchProducts.product");

    public string PickupCodeLabel => Translate("workbenchProducts.pickupCode");

    public string StateLabel => Translate("workbenchProducts.state");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    public string ReloadLabel => Translate("common.reload");

    public string PrintLabel => Translate("workbenchProducts.printCards");

    public string ReprintLabel => Translate("workbenchProducts.reprint");

    public string HandOverLabel => Translate("workbenchProducts.handOver");

    public string CancelProductLabel => Translate("workbenchProducts.cancel");

    private string? ShownHref => _products?.FindLinkHref("self");

    public override Task LoadAsync() => RunUserOperationAsync(async () =>
    {
        await LoadPageAsync(null, keepSelection: false);
        await StartListeningAsync();
    });

    /// <summary>Stops listening to live updates.</summary>
    public void Dispose() => _liveUpdates.Dispose();

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(Heading), nameof(ShowAllLabel), nameof(FindByCodeLabel), nameof(MadeAtLabel), nameof(CharacterLabel),
                     nameof(WorkbenchLabel), nameof(KindLabel), nameof(ProductLabel), nameof(PickupCodeLabel), nameof(StateLabel),
                     nameof(PreviousLabel), nameof(NextLabel), nameof(ReloadLabel), nameof(PrintLabel), nameof(ReprintLabel),
                     nameof(HandOverLabel), nameof(CancelProductLabel), nameof(LiveUpdatesNote), nameof(SelectionNote),
                     nameof(Placeholder)
                 })
        {
            OnPropertyChanged(name);
        }

        _relabelCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     PreviousPageCommand, NextPageCommand, ReloadCommand, FindByCodeCommand, PrintCommand, ReprintCommand,
                     HandOverCommand, CancelProductCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private AsyncCommand Command(Func<Task> operation, Func<bool> canExecute) =>
        new(() => RunUserOperationAsync(operation), HandleUnexpectedFailure, canExecute);

    private AsyncCommand PageCommand(string relation) =>
        Command(() => LoadPageAsync(_products?.FindLinkHref(relation), keepSelection: false),
            () => !IsBusy && _products?.FindLinkHref(relation) is not null);

    /// <summary>
    /// Runs the user's own load or action. Live reloads wait until it ends, so a change the user makes does not count
    /// as a dropped selection.
    /// </summary>
    private Task RunUserOperationAsync(Func<Task> operation) =>
        _liveUpdates.HoldReloadsAsync(() => RunAsync(() =>
        {
            SetDroppedCount(0);
            return operation();
        }));

    private Task ReportAndReloadAsync(string result) =>
        ReportAndReloadAsync(result, () => LoadPageAsync(ShownHref, keepSelection: false), "workbenchProducts.notReloaded");

    /// <summary>Loads the shown page again and, when the connection was lost for good, listens again.</summary>
    private Task ReloadAsync() => RunUserOperationAsync(async () =>
    {
        await LoadPageAsync(ShownHref, keepSelection: true);
        await StartListeningAsync();
    });

    private Task FindByCodeAsync()
    {
        _searchedCode = string.IsNullOrWhiteSpace(PickupCodeText) ? null : PickupCodeText.Trim();
        return LoadPageAsync(null, keepSelection: false);
    }

    /// <summary>
    /// Loads <paramref name="href"/> when following a link, otherwise the first page of what the switch and the search
    /// ask for. Only the newest load is shown. A page past the end, left behind when its products moved on, gives way
    /// to the last one.
    /// </summary>
    private async Task LoadPageAsync(string? href, bool keepSelection)
    {
        var generation = ++_loadGeneration;
        var collection = await GetAsync(href ?? _productsHref);
        if (href is null && (ShowAll || _searchedCode is not null))
        {
            var filter = collection.FindAction("filter-products") ?? throw MissingAction();
            collection = await GetAsync(filter.ToQueryHref(new Dictionary<string, string?>
            {
                ["all"] = ShowAll ? "true" : null,
                ["pickupCode"] = _searchedCode
            }));
        }

        var page = ReadPage(collection);
        if (page.PageNumber > page.PageCount && collection.FindLinkHref(SirenRelations.Previous) is { } last)
        {
            collection = await GetAsync(last);
            page = ReadPage(collection);
        }

        if (generation != _loadGeneration)
        {
            return;
        }

        _products = collection;
        _page = page;
        IsLoaded = true;
        _liveUpdates.OnLoaded();
        CanWrite = collection.FindAction("print-products") is not null;
        PageText = string.Format(CultureInfo.CurrentCulture, Translate("players.page"), page.PageNumber, page.PageCount, page.TotalCount);
        OnPropertyChanged(nameof(PageText));
        ShowProducts(collection, keepSelection);
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(HasPlaceholder));
        NotifyCommandsChanged();
    }

    private static WorkbenchProductCollectionProperties ReadPage(SirenEntity collection) =>
        SirenProperties.Read<WorkbenchProductCollectionProperties>(collection.Properties);

    /// <summary>
    /// Refills the list. A kept selection holds only the products still on the page and in the state the user saw, so
    /// no action runs on a product that changed meanwhile; the note says how many were dropped.
    /// </summary>
    private void ShowProducts(SirenEntity collection, bool keepSelection)
    {
        var selected = keepSelection
            ? SelectedProducts.ToDictionary(item => item.Product.ProductId, item => item.Product.State)
            : [];
        ReplaceAll(Products, (collection.Entities ?? []).Select(ToListItem));
        ReplaceAll(SelectedProducts, Products.Where(item =>
            selected.TryGetValue(item.Product.ProductId, out var state) && state == item.Product.State));
        SetDroppedCount(_droppedCount + selected.Count - SelectedProducts.Count);
    }

    private void SetDroppedCount(int count)
    {
        if (_droppedCount == count)
        {
            return;
        }

        _droppedCount = count;
        OnPropertyChanged(nameof(SelectionNote));
        OnPropertyChanged(nameof(HasSelectionNote));
    }

    private WorkbenchProductListItem ToListItem(SirenSubEntity resource)
    {
        var product = SirenProperties.Read<WorkbenchProductProperties>(resource.Properties);
        return new WorkbenchProductListItem(
            resource,
            product,
            product.MadeAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            Translate($"workbenches.{product.Workbench}"),
            Translate($"eventPrints.kind.{product.CardKind}"),
            Translate($"workbenches.state{char.ToUpperInvariant(product.State[0])}{product.State[1..]}"));
    }

    private Task StartListeningAsync() =>
        _liveUpdates.StartAsync(_products?.FindLinkHref(SirenRelations.LiveUpdates), href =>
            ApiClient.ListenForWorkbenchProductsAsync(ApiBaseUrl, href, new WorkbenchProductLiveHandlers(
                _liveUpdates.RequestReloadAsync, _liveUpdates.OnReconnectedAsync, _liveUpdates.OnConnectionLostAsync)));

    /// <summary>Loads the shown page after a live notice, without marking the screen busy or clearing its status.</summary>
    private async Task ReloadShownPageAsync()
    {
        if (!_liveUpdates.MayReload() || ShownHref is not { } shown)
        {
            return;
        }

        await ReloadLiveAsync(_liveUpdates, () => LoadPageAsync(shown, keepSelection: true));
    }

    private void NotifyLiveUpdatesNoteChanged()
    {
        OnPropertyChanged(nameof(LiveUpdatesNote));
        OnPropertyChanged(nameof(HasLiveUpdatesNote));
    }

    /// <summary>Items, substances and new datapads print on different cards, so one print holds only one kind.</summary>
    private bool CanPrint() =>
        !IsBusy && SelectedProducts.Count > 0 && _products?.FindAction("print-products") is not null
        && SelectedProducts.All(item => item.Product.State == WorkbenchProductProperties.Waiting)
        && SelectedProducts.Select(item => item.Product.CardKind).Distinct().Count() == 1;

    private bool CanActOnOne(string actionName) =>
        !IsBusy && SelectedProducts.Count == 1 && SelectedProducts[0].Resource.FindAction(actionName) is not null;

    private WorkbenchProductListItem OneSelected() => SelectedProducts.SingleOrDefault() ?? throw MissingAction();

    /// <summary>
    /// Prints one card for each selected product, in the order of the list. A print that got no answer keeps its
    /// identifier, so printing the same products again returns the copies it already made. The products may be printed by
    /// then, and a live reload deselects them, so the message points to the reprint.
    /// </summary>
    private async Task PrintAsync()
    {
        var productIds = Products.Where(SelectedProducts.Contains).Select(item => item.Product.ProductId).ToArray();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            TranslatePlural("workbenchProducts.confirmPrint", productIds.Length),
            PrintLabel,
            Translate("common.back")));
        if (!confirmed || await WasAlreadyDoneAsync(productIds))
        {
            return;
        }

        var printId = _unansweredPrint is { } unanswered && unanswered.ProductIds.SequenceEqual(productIds)
            ? unanswered.PrintId
            : Guid.NewGuid();
        var printedKey = PrintsDatapads() ? "datapads.printed" : "workbenchProducts.printed";
        _unansweredPrint = (printId, productIds);
        byte[] pdf;
        try
        {
            pdf = await DownloadAsync(_products?.FindAction("print-products"), new { printId, productIds });
        }
        catch (Exception failure) when (failure is HttpRequestException or TaskCanceledException
                                            or ManagementApiException { StatusCode: >= HttpStatusCode.InternalServerError })
        {
            StatusMessage = Translate("workbenchProducts.printUnanswered");
            return;
        }

        _unansweredPrint = null;
        await ReportAndReloadAsync(await _dialogs.OpenPdfAsync(pdf, CardsFileName)
            ? Translate(printedKey)
            : Translate("workbenchProducts.printedNotOpened"));
    }

    /// <summary>The reprint every selected product offers, or <see langword="null"/> when one has no card to reprint.</summary>
    private SirenAction? ReprintAction()
    {
        var actions = SelectedProducts.Select(item => item.Resource.FindAction("reprint-product-card")).ToArray();
        return actions.Length > 0 && actions.All(action => action is not null && action.Href == actions[0]?.Href) ? actions[0] : null;
    }

    private async Task ReprintAsync()
    {
        var reprintsDatapads = PrintsDatapads();
        var copyIds = Products.Where(SelectedProducts.Contains).Select(item => item.Product.CopyId).ToArray();
        var pdf = await DownloadAsync(ReprintAction(), new { copyIds });
        StatusMessage = !await _dialogs.OpenPdfAsync(pdf, CardsFileName) ? Translate("players.cardsPreviewFailed")
            : reprintsDatapads ? null
            : Translate("substances.reprinted");
    }

    /// <summary>Whether the selection prints on datapad cards, which have one side: no message then asks for both.</summary>
    private bool PrintsDatapads() =>
        SelectedProducts.Any(item => item.Product.CardKind == WorkbenchProductProperties.DatapadCard);

    private Task<byte[]> DownloadAsync(SirenAction? action, object body) =>
        ApiClient.DownloadActionAsync(
            ApiBaseUrl, action ?? throw MissingAction(), JsonSerializer.SerializeToElement(body, JsonOptions), PdfMediaType, Locale);

    private async Task HandOverAsync()
    {
        var product = OneSelected();
        var result = string.Empty;
        var handOver = new ProductHandOverViewModel(Localizer, Locale, product, async editor =>
        {
            var pickupCode = editor.PickupCodeText.Trim();
            if (pickupCode.Length == 0)
            {
                editor.ErrorMessage = Localizer.TranslateApiError("errors.wrongPickupCode", Locale);
                return false;
            }

            return await SubmitEditorAsync(editor, async () =>
                result = await SubmitOnceAsync(product, "hand-over-product", HandOverAction, pickupCode,
                    requestId => new { requestId, pickupCode }), null);
        });
        await _dialogs.ShowHandOverAsync(handOver);
        if (handOver.IsSaved)
        {
            await ReportAndReloadAsync(result);
        }
    }

    /// <summary>Cancels the selected product after a confirmation, saying which state the user saw.</summary>
    private async Task CancelProductAsync()
    {
        var product = OneSelected();
        var sawPrinted = product.Product.State == WorkbenchProductProperties.Printed;
        var archivesDatapad = sawPrinted && product.Product.CardKind == WorkbenchProductProperties.DatapadCard;
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            Translate(archivesDatapad ? "workbenchProducts.confirmCancelPrintedDatapad" : "workbenchProducts.confirmCancel"),
            CancelProductLabel,
            Translate("common.back")));
        if (!confirmed)
        {
            return;
        }

        var result = await SubmitOnceAsync(product, "cancel-product", CancelAction, sawPrinted.ToString(),
            requestId => new { requestId, sawPrinted });
        await ReportAndReloadAsync(result);
    }

    /// <summary>
    /// Submits a change that must not run twice. After a lost reply the same change is sent again under its old
    /// identifier, and the server returns its first result; any other change first closes the old one, and is not sent
    /// when that had gone through after all.
    /// </summary>
    /// <returns>What to tell the user.</returns>
    private async Task<string> SubmitOnceAsync(
        WorkbenchProductListItem product, string actionName, string kind, string content, Func<Guid, object> body)
    {
        var productId = product.Product.ProductId;
        var isRepeat = _unansweredRequests.TryGetValue(productId, out var old) && old.Kind == kind && old.Content == content;
        if (!isRepeat && await WasAlreadyDoneAsync([productId]))
        {
            return Translate("workbenchProducts.alreadyDone");
        }

        var requestId = isRepeat ? old!.RequestId : Guid.NewGuid();
        _unansweredRequests[productId] = new UnansweredRequest(requestId, kind, content);
        try
        {
            await SubmitAsync(product.Resource.FindAction(actionName) ?? throw MissingAction(),
                JsonSerializer.SerializeToElement(body(requestId), JsonOptions));
        }
        catch (ManagementApiException refusal) when (refusal.StatusCode < HttpStatusCode.InternalServerError)
        {
            _unansweredRequests.Remove(productId);
            throw;
        }

        _unansweredRequests.Remove(productId);
        return Translate("actions.completed");
    }

    /// <summary>
    /// Closes the unanswered requests of these products before something else is done with them. When one had gone
    /// through, the list is loaded again and says so, and the new action must stop.
    /// </summary>
    private async Task<bool> WasAlreadyDoneAsync(IEnumerable<Guid> productIds)
    {
        var anySucceeded = false;
        foreach (var productId in productIds)
        {
            if (!_unansweredRequests.TryGetValue(productId, out var old))
            {
                continue;
            }

            var closed = await SubmitAsync(_products?.FindAction("close-request") ?? throw MissingAction(),
                JsonSerializer.SerializeToElement(new { requestId = old.RequestId, action = old.Kind }, JsonOptions));
            _unansweredRequests.Remove(productId);
            anySucceeded |= SirenProperties.Read<ClosedWorkbenchProductRequestProperties>(closed.Properties).Succeeded;
        }

        if (anySucceeded)
        {
            await ReportAndReloadAsync(Translate("workbenchProducts.alreadyDone"));
        }

        return anySucceeded;
    }

    /// <param name="Kind">The action, as the API names it when the request is closed.</param>
    /// <param name="Content">What was sent, to tell a repeat from another request.</param>
    private sealed record UnansweredRequest(Guid RequestId, string Kind, string Content);
}
