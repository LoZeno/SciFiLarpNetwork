using System.Runtime.CompilerServices;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api.CardTemplates;

namespace SciFiLarpNetwork.Management.ViewModels.CardTemplates;

/// <summary>
/// One card kind on the card templates screen: its title, whether its template is the default or an uploaded one,
/// its commands, and Typst's error for the last file of this kind that was rejected.
/// </summary>
public sealed class CardTemplateRowViewModel : ObservableViewModel
{
    internal const string PreviewAction = "preview-card-template";
    internal const string UploadAction = "upload-card-template";
    internal const string ResetAction = "reset-card-template";
    private string _title = string.Empty;
    private string _state = string.Empty;
    private string? _templateError;

    internal CardTemplateRowViewModel(CardTemplateScreenViewModel screen, string href)
    {
        Href = href;
        DownloadCommand = new AsyncCommand(() => screen.DownloadAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanDownload(this));
        PreviewFileCommand = new AsyncCommand(() => screen.PreviewFileAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanRun(this, PreviewAction));
        UploadCommand = new AsyncCommand(() => screen.UploadAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanRun(this, UploadAction));
        ResetCommand = new AsyncCommand(() => screen.ResetAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanRun(this, ResetAction));
    }

    public string Href { get; }

    /// <summary>The card kind, for example <c>character</c> or <c>item</c>.</summary>
    public string Kind => Properties?.Kind ?? string.Empty;

    public string Title
    {
        get => _title;
        private set => SetField(ref _title, value);
    }

    /// <summary>"Default", or who uploaded the template in use and when, in the screen's language.</summary>
    public string State
    {
        get => _state;
        private set => SetField(ref _state, value);
    }

    /// <summary>Typst's error for the last file of this kind that was previewed or uploaded, if it was rejected.</summary>
    public string? TemplateError
    {
        get => _templateError;
        internal set
        {
            if (_templateError == value)
            {
                return;
            }

            _templateError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasTemplateError));
        }
    }

    public bool HasTemplateError => !string.IsNullOrEmpty(TemplateError);

    public AsyncCommand DownloadCommand { get; }

    public AsyncCommand PreviewFileCommand { get; }

    public AsyncCommand UploadCommand { get; }

    public AsyncCommand ResetCommand { get; }

    internal SirenEntity? Template { get; private set; }

    internal CardTemplateProperties? Properties { get; private set; }

    internal void Show(SirenEntity template, CardTemplateProperties properties, string state)
    {
        Template = template;
        Properties = properties;
        Title = properties.Title;
        State = state;
        OnPropertyChanged(nameof(Kind));
        NotifyCommandsChanged();
    }

    internal void NotifyCommandsChanged()
    {
        DownloadCommand.NotifyCanExecuteChanged();
        PreviewFileCommand.NotifyCanExecuteChanged();
        UploadCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
    }

    private void SetField(ref string field, string value, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }
}
