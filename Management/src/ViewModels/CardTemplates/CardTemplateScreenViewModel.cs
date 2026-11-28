using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.CardTemplates;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.CardTemplates;

/// <summary>
/// The card templates screen: one row per card kind the API lists, each showing whether its template is the default
/// or an uploaded one, with the commands to download it and, for administrators, to preview a file, upload it, or
/// reset to the default. The screen has one status line for every row.
/// </summary>
public sealed class CardTemplateScreenViewModel : ScreenViewModel
{
    /// <summary>The largest template file accepted, in bytes (256 KB), the same limit the API enforces.</summary>
    public const int MaximumTemplateByteCount = 256 * 1024;

    private const string TemplateMediaType = "text/plain";
    private const string PdfMediaType = "application/pdf";
    private const string TemplateErrorKey = "template";
    private const string StaleVersionCode = "errors.staleVersion";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ICardTemplateDialogService _dialogs;
    private readonly string _templatesHref;
    private readonly AsyncCommand _reloadCommand;

    public CardTemplateScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        ICardTemplateDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string templatesHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _templatesHref = templatesHref;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
    }

    /// <summary>The card kinds, in the order the API lists them.</summary>
    public ObservableCollection<CardTemplateRowViewModel> Templates { get; } = [];

    public string Heading => Translate("api.cardTemplates");

    public string DownloadLabel => Translate("cardTemplates.download");

    public string PreviewFileLabel => Translate("cardTemplates.previewFile");

    public string UploadLabel => Translate("cardTemplates.upload");

    public string ResetLabel => Translate("cardTemplates.reset");

    public string TemplateErrorLabel => Translate("cardTemplates.typstError");

    private CultureInfo Culture => CultureInfo.GetCultureInfo(Locale);

    public override Task LoadAsync() => RunAsync(LoadTemplatesAsync);

    internal Task DownloadAsync(CardTemplateRowViewModel row) => RunAsync(() => DownloadTemplateAsync(row));

    internal Task PreviewFileAsync(CardTemplateRowViewModel row) => RunAsync(() => PreviewTemplateFileAsync(row));

    internal Task UploadAsync(CardTemplateRowViewModel row) => RunAsync(() => UploadTemplateAsync(row));

    internal Task ResetAsync(CardTemplateRowViewModel row) => RunAsync(() => ResetTemplateAsync(row));

    internal bool CanDownload(CardTemplateRowViewModel row) =>
        !IsBusy && row.Template?.FindLinkHref(SirenRelations.TemplateSource) is not null;

    internal bool CanRun(CardTemplateRowViewModel row, string actionName) =>
        !IsBusy && row.Template?.FindAction(actionName) is not null;

    internal void ReportUnexpectedFailure(Exception exception) => HandleUnexpectedFailure(exception);

    private protected override void OnLocaleChanged()
    {
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(DownloadLabel));
        OnPropertyChanged(nameof(PreviewFileLabel));
        OnPropertyChanged(nameof(UploadLabel));
        OnPropertyChanged(nameof(ResetLabel));
        OnPropertyChanged(nameof(TemplateErrorLabel));
        _reloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var row in Templates)
        {
            row.NotifyCommandsChanged();
        }
    }

    private async Task LoadTemplatesAsync()
    {
        var collection = await GetAsync(_templatesHref);
        var hrefs = (collection.Entities ?? []).Select(entity => entity.Href ?? throw MissingAction()).ToList();
        if (hrefs.Count == 0)
        {
            throw MissingAction();
        }

        if (!hrefs.SequenceEqual(Templates.Select(row => row.Href), StringComparer.Ordinal))
        {
            ReplaceAll(Templates, hrefs.Select(href => new CardTemplateRowViewModel(this, href)));
        }

        foreach (var row in Templates)
        {
            var template = await GetAsync(row.Href);
            var properties = SirenProperties.Read<CardTemplateProperties>(template.Properties);
            row.Show(template, properties, StateText(properties));
        }

        IsLoaded = true;
        CanWrite = Templates.Any(row => row.Template?.FindAction(CardTemplateRowViewModel.UploadAction) is not null);
        NotifyCommandsChanged();
    }

    private string StateText(CardTemplateProperties properties) =>
        properties.IsDefault
            ? Translate("cardTemplates.default")
            : string.Format(Culture, Translate("cardTemplates.uploaded"), properties.UploadedBy,
                properties.UploadedAtUtc?.ToLocalTime().ToString("g", Culture));

    private async Task DownloadTemplateAsync(CardTemplateRowViewModel row)
    {
        var href = row.Template?.FindLinkHref(SirenRelations.TemplateSource) ?? throw MissingAction();
        var content = await ApiClient.GetFileAsync(ApiBaseUrl, href, TemplateMediaType, Locale);
        if (await _dialogs.SaveTemplateAsync(content, $"{row.Kind}-cards.typ", Translate("cardTemplates.fileType")))
        {
            StatusMessage = Translate("cardTemplates.downloaded");
        }
    }

    private async Task PreviewTemplateFileAsync(CardTemplateRowViewModel row)
    {
        var action = row.Template?.FindAction(CardTemplateRowViewModel.PreviewAction) ?? throw MissingAction();
        if (await PickCheckedTemplateAsync(row) is not { } content)
        {
            return;
        }

        var pdf = await WithTemplateErrorAsync(row, () => ApiClient.DownloadActionAsync(
            ApiBaseUrl, action, JsonSerializer.SerializeToElement(new { content }, JsonOptions), PdfMediaType, Locale));
        if (!await _dialogs.PreviewPdfAsync(pdf, $"{row.Kind}-cards-preview.pdf"))
        {
            StatusMessage = Translate("cardTemplates.previewFailed");
        }
    }

    private async Task UploadTemplateAsync(CardTemplateRowViewModel row)
    {
        var action = row.Template?.FindAction(CardTemplateRowViewModel.UploadAction) ?? throw MissingAction();
        if (await PickCheckedTemplateAsync(row) is not { } content)
        {
            return;
        }

        var version = row.Properties?.Version ?? 0;
        await ReloadOnStaleAsync(() => WithTemplateErrorAsync(row, () =>
            SubmitAsync(action, JsonSerializer.SerializeToElement(new { version, content }, JsonOptions))));
        await LoadTemplatesAsync();
        StatusMessage = Translate("cardTemplates.saved");
    }

    private async Task ResetTemplateAsync(CardTemplateRowViewModel row)
    {
        var action = row.Template?.FindAction(CardTemplateRowViewModel.ResetAction) ?? throw MissingAction();
        ClearTemplateErrors();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            Translate($"cardTemplates.confirmReset.{row.Kind}"),
            Translate("cardTemplates.reset"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        var version = row.Properties?.Version ?? 0;
        await ReloadOnStaleAsync(() =>
            SubmitAsync(action, JsonSerializer.SerializeToElement(new { version }, JsonOptions)));
        await LoadTemplatesAsync();
        StatusMessage = Translate("cardTemplates.resetDone");
    }

    /// <returns>The chosen file, or <see langword="null"/> when the user cancels or the file is too large or empty.</returns>
    private async Task<byte[]?> PickCheckedTemplateAsync(CardTemplateRowViewModel row)
    {
        ClearTemplateErrors();
        var content = await _dialogs.PickTemplateAsync();
        if (content is { Length: > MaximumTemplateByteCount })
        {
            StatusMessage = Localizer.TranslateApiError("errors.cardTemplateTooLarge", Locale);
            return null;
        }

        if (content is { Length: 0 })
        {
            StatusMessage = Localizer.TranslateApiError("errors.invalidCardTemplate", Locale);
            row.TemplateError = Translate("cardTemplates.emptyFile");
            return null;
        }

        return content;
    }

    /// <summary>A new attempt on any row hides older Typst errors, so a box never describes a file no longer in play.</summary>
    private void ClearTemplateErrors()
    {
        foreach (var row in Templates)
        {
            row.TemplateError = null;
        }
    }

    private static async Task<T> WithTemplateErrorAsync<T>(CardTemplateRowViewModel row, Func<Task<T>> request)
    {
        try
        {
            return await request();
        }
        catch (ManagementApiException failure) when (failure.Errors.TryGetValue(TemplateErrorKey, out var details))
        {
            row.TemplateError = string.Join(Environment.NewLine, details);
            throw;
        }
    }

    /// <summary>After a stale-version conflict, loads the latest templates so the next attempt uses their versions.</summary>
    private async Task ReloadOnStaleAsync(Func<Task<SirenEntity>> request)
    {
        try
        {
            await request();
        }
        catch (ManagementApiException failure) when (failure.ErrorCode == StaleVersionCode)
        {
            await LoadTemplatesAsync();
            throw;
        }
    }
}
