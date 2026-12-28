using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels;

/// <summary>
/// Shared behavior of the purpose-built screens: following advertised links and actions, the busy state, localized
/// status and error messages, and reporting an expired session. Screens follow only what the API advertises, so
/// readers see no change commands and the server still authorizes and validates every change.
/// </summary>
public abstract class ScreenViewModel : ObservableViewModel, IManagementScreen
{
    private const string StaleVersionCode = "errors.staleVersion";
    private readonly IManagementApiClient _apiClient;
    private readonly string _apiBaseUrl;
    private string _locale;
    private bool _isBusy;
    private bool _canWrite;
    private string? _statusMessage;
    private int _runningOperations;

    private protected ScreenViewModel(IManagementApiClient apiClient, IManagementLocalizer localizer, string apiBaseUrl, string locale)
    {
        _apiClient = apiClient;
        Localizer = localizer;
        _apiBaseUrl = apiBaseUrl;
        _locale = locale;
    }

    /// <inheritdoc />
    public event EventHandler? SessionExpired;

    public string Locale
    {
        get => _locale;
        set
        {
            if (_locale == value)
            {
                return;
            }

            _locale = value;
            OnPropertyChanged();
            OnLocaleChanged();
        }
    }

    public bool CanWrite
    {
        get => _canWrite;
        private protected set
        {
            if (_canWrite == value)
            {
                return;
            }

            _canWrite = value;
            OnPropertyChanged();
            NotifyCommandsChanged();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (_isBusy == value)
            {
                return;
            }

            _isBusy = value;
            OnPropertyChanged();
            NotifyCommandsChanged();
        }
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private protected set
        {
            if (_statusMessage == value)
            {
                return;
            }

            _statusMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasStatusMessage));
        }
    }

    public bool HasStatusMessage => !string.IsNullOrEmpty(StatusMessage);

    /// <inheritdoc />
    public bool IsLoaded { get; private protected set; }

    private protected IManagementApiClient ApiClient => _apiClient;

    private protected string ApiBaseUrl => _apiBaseUrl;

    private protected IManagementLocalizer Localizer { get; }

    public abstract Task LoadAsync();

    /// <summary>Called after the locale changes, to relabel the screen and reload localized data.</summary>
    private protected abstract void OnLocaleChanged();

    /// <summary>Called when the busy or write state changes, so commands can re-evaluate whether they may run.</summary>
    private protected abstract void NotifyCommandsChanged();

    private protected string Translate(string key) => Localizer.Translate(key, Locale);

    private protected string TranslatePlural(string key, long count) =>
        string.Format(CultureInfo.CurrentCulture, Localizer.TranslatePlural(key, Locale, count), count);

    private protected Task<SirenEntity> GetAsync(string href) =>
        _apiClient.GetResourceAsync(_apiBaseUrl, href, Locale);

    private protected Task<SirenEntity> SubmitAsync(SirenAction action, JsonElement? body) =>
        _apiClient.SubmitActionAsync(_apiBaseUrl, action, body, Locale);

    /// <summary>Runs a screen operation, keeping the screen busy until every running operation has finished.</summary>
    private protected async Task RunAsync(Func<Task> operation)
    {
        _runningOperations++;
        IsBusy = true;
        StatusMessage = null;
        try
        {
            await operation();
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            StatusMessage = Report(failure);
        }
        finally
        {
            _runningOperations--;
            IsBusy = _runningOperations > 0;
        }
    }

    /// <summary>
    /// Tells the user what was done and loads what the screen shows again. What was done is told even when only the
    /// reload fails, or the user would do it once more. An ended session is reported like everywhere else.
    /// </summary>
    /// <param name="notReloadedKey">The text added to <paramref name="result"/> when the reload fails.</param>
    private protected async Task ReportAndReloadAsync(string result, Func<Task> reload, string notReloadedKey)
    {
        StatusMessage = result;
        try
        {
            await reload();
        }
        catch (Exception failure) when (IsExpectedFailure(failure)
                                        && failure is not ManagementApiException { StatusCode: HttpStatusCode.Unauthorized })
        {
            StatusMessage = $"{result} {Translate(notReloadedKey)}";
        }
    }

    /// <summary>
    /// Submits a dialog's change. A failure is shown in the dialog, which stays open; after a stale-version conflict
    /// <paramref name="reloadAfterConflict"/> loads the latest values into the dialog.
    /// </summary>
    private protected async Task<bool> SubmitEditorAsync(
        CatalogEditorViewModel editor,
        Func<Task> submit,
        Func<Task>? reloadAfterConflict)
    {
        try
        {
            await submit();
            return true;
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            var message = Report(failure);
            if (failure is ManagementApiException { ErrorCode: StaleVersionCode } && reloadAfterConflict is not null)
            {
                message = await TryReloadAfterConflictAsync(reloadAfterConflict) ?? message;
            }

            editor.ErrorMessage = message;
            return false;
        }
    }

    /// <summary>
    /// Whether a screen can tell the user about the failure. Screens pass no cancellation token, so a
    /// <see cref="TaskCanceledException"/> can only be the HTTP client's timeout.
    /// </summary>
    private protected static bool IsExpectedFailure(Exception failure) =>
        failure is ManagementApiException or HttpRequestException or TaskCanceledException or JsonException
            or InvalidOperationException or UriFormatException;

    /// <summary>Explains the failure to the user and, when the session has ended, raises <see cref="SessionExpired"/>.</summary>
    private protected string Report(Exception failure)
    {
        RaiseIfSessionExpired(failure);
        return Explain(failure);
    }

    /// <summary>Runs a live reload. Its failure is shown in the live-updates note.</summary>
    private protected Task ReloadLiveAsync(ScreenLiveUpdates liveUpdates, Func<Task> load) =>
        liveUpdates.ReloadAsync(load, IsExpectedFailure, RaiseIfSessionExpired);

    /// <summary>Why the screen may be out of date: no live updates, or a live reload that failed.</summary>
    private protected string? DescribeNote(ScreenLiveUpdates liveUpdates) => liveUpdates switch
    {
        { NoteKey: { } key } => Translate(key),
        { ReloadFailure: { } failure } => Explain(failure),
        _ => null
    };

    private void RaiseIfSessionExpired(Exception failure)
    {
        if (failure is ManagementApiException { StatusCode: HttpStatusCode.Unauthorized })
        {
            SessionExpired?.Invoke(this, EventArgs.Empty);
        }
    }

    private string Explain(Exception failure) => failure switch
    {
        ManagementApiException apiFailure => Describe(apiFailure),
        HttpRequestException or TaskCanceledException => Translate("app.connectionError"),
        UriFormatException => Translate("validation.invalid"),
        MissingApiLinkException => Translate("actions.notOffered"),
        InvalidOperationException => Translate("actions.unsupported"),
        _ => Translate("common.error")
    };

    /// <summary>The localized text of an API failure. Override it for a text that names something from the error details.</summary>
    private protected virtual string Describe(ManagementApiException failure) =>
        Localizer.TranslateApiError(failure.ErrorCode, Locale);

    private protected static InvalidOperationException MissingAction() => new MissingApiLinkException();

    private protected void HandleUnexpectedFailure(Exception exception)
    {
        Trace.TraceError("Unhandled management screen exception: {0}", exception);
        StatusMessage = Translate("common.error");
    }

    private protected static void ReplaceAll<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }

    private async Task<string?> TryReloadAfterConflictAsync(Func<Task> reload)
    {
        try
        {
            await reload();
            return null;
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            return Report(failure);
        }
    }
}
