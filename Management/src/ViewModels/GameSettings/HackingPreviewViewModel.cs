using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api.GameSettings;
using SciFiLarpNetwork.Management.Api.Skills;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>
/// The table of what the hacking settings give, also before they are saved (SPEC-26). The API works it out, so this
/// application holds no copy of the rules. One question is under way at a time, and only the answer to the latest
/// values is shown.
/// </summary>
public sealed class HackingPreviewViewModel : ObservableViewModel
{
    private readonly GameSettingsScreenViewModel _screen;
    private Question? _latest;
    private bool _isAsking;
    private bool _isUpdating;
    private string? _message;

    internal HackingPreviewViewModel(GameSettingsScreenViewModel screen)
    {
        _screen = screen;
    }

    public ObservableCollection<HackingPreviewRow> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    /// <summary>Why there is no table, or <see langword="null"/> while it is shown.</summary>
    public string? Message
    {
        get => _message;
        private set
        {
            _message = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasMessage));
        }
    }

    public bool HasMessage => Message is not null;

    /// <summary>Whether what is shown belongs to earlier values, because the answer to the latest ones is under way.</summary>
    public bool IsUpdating
    {
        get => _isUpdating;
        private set
        {
            _isUpdating = value;
            OnPropertyChanged();
        }
    }

    public string Heading => Translate("preview");

    public string Hint => Translate("previewHint");

    public string LevelHeading => Translate("previewLevel");

    public string HitsHeading => Translate("previewHits");

    public string CooldownHeading => Translate("previewCooldown");

    public string DurationHeading => Translate("previewDuration");

    public string KeysHeading => Translate("previewKeys");

    public string ShortestTimeHeading => Translate("previewShortestTime");

    public string SmallFolderHeading => Translate("previewSmallFolder");

    public string LargeFolderHeading => Translate("previewLargeFolder");

    /// <summary>Shows what the values give, in the screen's language.</summary>
    /// <param name="values">The edited values, or <see langword="null"/> while one is not valid.</param>
    internal async Task ShowAsync(SirenAction action, JsonElement? values)
    {
        _latest = values is { } asked ? new Question(action, asked) : null;
        IsUpdating = _latest is not null;
        if (_latest is null)
        {
            Show([], Translate("previewNeedsValidValues"));
        }

        if (_isAsking)
        {
            return;
        }

        _isAsking = true;
        try
        {
            while (IsUpdating && _latest is { } question)
            {
                await AnswerAsync(question);
            }
        }
        finally
        {
            _isAsking = false;
        }
    }

    /// <summary>Shows the headings in the current language.</summary>
    internal void Relabel()
    {
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(LevelHeading));
        OnPropertyChanged(nameof(HitsHeading));
        OnPropertyChanged(nameof(CooldownHeading));
        OnPropertyChanged(nameof(DurationHeading));
        OnPropertyChanged(nameof(KeysHeading));
        OnPropertyChanged(nameof(ShortestTimeHeading));
        OnPropertyChanged(nameof(SmallFolderHeading));
        OnPropertyChanged(nameof(LargeFolderHeading));
    }

    private async Task AnswerAsync(Question question)
    {
        var (preview, failure) = await _screen.PreviewAsync(question.Action, question.Values);
        if (ReferenceEquals(question, _latest))
        {
            IsUpdating = false;
            Show(
                preview is null
                    ? []
                    : SirenProperties.Read<HackingPreviewProperties>(preview.Properties).Rows.Select(ToRow),
                failure);
        }
    }

    private void Show(IEnumerable<HackingPreviewRow> rows, string? message)
    {
        HackingPreviewRow[] shown = [.. rows];
        Rows.Clear();
        foreach (var row in shown)
        {
            Rows.Add(row);
        }

        OnPropertyChanged(nameof(HasRows));
        Message = message;
    }

    private HackingPreviewRow ToRow(HackingPreviewLevel level) =>
        new(
            Number(level.Level),
            Number(level.RequiredHits),
            Time(level.CooldownSeconds),
            Time(level.DurationSeconds),
            Number(level.EncryptionKeys),
            Time(level.ShortestEncryptionSeconds),
            Time(level.SmallFolderSeconds),
            Time(level.LargeFolderSeconds));

    private string Time(long seconds)
    {
        var (minutes, rest) = Math.DivRem(seconds, 60);
        return minutes == 0 ? Format("seconds", rest)
            : rest == 0 ? Format("minutes", minutes)
            : Format("minutesAndSeconds", minutes, rest);
    }

    private string Format(string key, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, Translate(key), values);

    private string Translate(string key) => _screen.TranslateText($"gameSettings.{key}");

    private static string Number(long value) => value.ToString(CultureInfo.CurrentCulture);

    private sealed record Question(SirenAction Action, JsonElement Values);
}
