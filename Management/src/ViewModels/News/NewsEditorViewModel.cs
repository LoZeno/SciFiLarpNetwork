using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <summary>
/// The story dialog, for a new story or an edit: network, author, title, start and end in the computer's time zone,
/// hacking difficulty, and a Markdown text in the shared <see cref="ContentBodyEditor"/>. A new story's
/// identifier is chosen once when the dialog opens, so saving again after a failure never creates it twice.
/// </summary>
public sealed class NewsEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<string, Task<IReadOnlyList<CharacterChoice>>> _search;
    private readonly Func<NewsEditorViewModel, Task<bool>> _submit;
    private string _searchText = string.Empty;
    private string? _searchMessage;
    private CharacterChoice? _foundCharacter;
    private CharacterChoice? _author;
    private NetworkChoice? _network;
    private string _storyTitle = string.Empty;
    private string? _byline;
    private StoredStoryValues? _stored;
    private DateTime? _startDate;
    private TimeSpan? _startTime;
    private DateTime? _endDate;
    private TimeSpan? _endTime;
    private decimal? _hackingDifficulty;

    /// <param name="version">The story version an edit is based on; <see langword="null"/> for a new story.</param>
    /// <param name="networks">The networks a story can be on: the enabled ones, and the story's own network.</param>
    internal NewsEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        NewsEditorLimits limits,
        TimeZoneInfo timeZone,
        IReadOnlyList<NetworkChoice> networks,
        long? version,
        Func<string, Task<IReadOnlyList<CharacterChoice>>> search,
        Func<Task<MediaChoice?>> chooseMedia,
        Func<Guid, MediaItem?> findMedia,
        Func<IReadOnlyCollection<Guid>, Task<bool>> loadPictures,
        Func<NewsEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Limits = limits;
        TimeZone = timeZone;
        Version = version;
        _search = search;
        _submit = submit;
        BodyEditor = new ContentBodyEditor(Translate, limits.MaximumBodyLength, limits.MaximumMediaPerStory, chooseMedia, findMedia,
            loadPictures, HandleUnexpectedEditorFailure);
        _hackingDifficulty = limits.MinimumHackingDifficulty;
        foreach (var network in networks)
        {
            Networks.Add(network);
        }

        SearchCommand = new AsyncCommand(SearchAsync, HandleSearchFailure, () => !string.IsNullOrWhiteSpace(SearchText));
        SetAuthorCommand = new DelegateCommand(() => Author = FoundCharacter, () => FoundCharacter is not null);
    }

    /// <summary>Chosen when the dialog opens and sent with every try of a new story.</summary>
    public Guid StoryId { get; } = Guid.NewGuid();

    /// <summary>The version an edit is based on; <see langword="null"/> for a new story.</summary>
    public long? Version { get; private set; }

    public bool IsEdit => Version is not null;

    public NewsEditorLimits Limits { get; }

    public TimeZoneInfo TimeZone { get; }

    public AsyncCommand SearchCommand { get; }

    public DelegateCommand SetAuthorCommand { get; }

    /// <summary>The story's text, toolbar, media and preview.</summary>
    public ContentBodyEditor BodyEditor { get; }

    public ObservableCollection<CharacterChoice> FoundCharacters { get; } = [];

    public ObservableCollection<NetworkChoice> Networks { get; } = [];

    public int MaximumTitleLength => Limits.MaximumTitleLength;

    public decimal MinimumHackingDifficulty => Limits.MinimumHackingDifficulty;

    /// <summary>The API reads the difficulty as a 32-bit whole number; the rules themselves have no maximum.</summary>
    public static decimal MaximumHackingDifficulty => int.MaxValue;

    public string NetworkLabel => Translate("news.network");

    public string AuthorLabel => Translate("news.author");

    public string SearchLabel => Translate("roster.search");

    public string SearchButtonLabel => Translate("players.search");

    public string SetAuthorLabel => Translate("news.setAuthor");

    public string StoryTitleLabel => Translate("news.title");

    public string BylineLabel => Translate("news.byline");

    public string BylineHint => Translate("news.bylineHint");

    public string StartLabel => Translate("news.startsAt");

    public string EndLabel => Translate("news.endsAt");

    public string HackingDifficultyLabel => Translate("news.hackingDifficulty");

    public string TimeZoneText => string.Format(CultureInfo.CurrentCulture, Translate("news.timeZone"), TimeZone.DisplayName);

    public string AuthorText => Author?.DisplayName ?? Translate("news.noAuthor");

    /// <summary>Who players see as the author.</summary>
    public string ShownAuthor => Byline ?? AuthorText;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            OnPropertyChanged();
            SearchCommand.NotifyCanExecuteChanged();
        }
    }

    public string? SearchMessage
    {
        get => _searchMessage;
        private set
        {
            if (_searchMessage == value)
            {
                return;
            }

            _searchMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSearchMessage));
        }
    }

    public bool HasSearchMessage => !string.IsNullOrEmpty(SearchMessage);

    public CharacterChoice? FoundCharacter
    {
        get => _foundCharacter;
        set
        {
            if (_foundCharacter == value)
            {
                return;
            }

            _foundCharacter = value;
            OnPropertyChanged();
            SetAuthorCommand.NotifyCanExecuteChanged();
        }
    }

    public CharacterChoice? Author
    {
        get => _author;
        set
        {
            if (_author == value)
            {
                return;
            }

            _author = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AuthorText));
            OnPropertyChanged(nameof(ShownAuthor));
        }
    }

    public NetworkChoice? Network
    {
        get => _network;
        set
        {
            if (_network == value)
            {
                return;
            }

            _network = value;
            OnPropertyChanged();
        }
    }

    public string StoryTitle
    {
        get => _storyTitle;
        set
        {
            if (_storyTitle == value)
            {
                return;
            }

            _storyTitle = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The name a planted story is signed with (SPEC-56); <see langword="null"/> for any other story.</summary>
    public string? Byline
    {
        get => _byline;
        set
        {
            if (_byline == value)
            {
                return;
            }

            _byline = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasByline));
            OnPropertyChanged(nameof(ShownAuthor));
        }
    }

    public bool HasByline => Byline is not null;

    public DateTime? StartDate
    {
        get => _startDate;
        set => SetValue(ref _startDate, value);
    }

    public TimeSpan? StartTime
    {
        get => _startTime;
        set => SetValue(ref _startTime, value);
    }

    public DateTime? EndDate
    {
        get => _endDate;
        set => SetValue(ref _endDate, value);
    }

    public TimeSpan? EndTime
    {
        get => _endTime;
        set => SetValue(ref _endTime, value);
    }

    public decimal? HackingDifficulty
    {
        get => _hackingDifficulty;
        set => SetValue(ref _hackingDifficulty, value);
    }

    /// <summary>Sets the start in the editor's time zone, to the minute.</summary>
    public void SetStart(DateTimeOffset instant)
    {
        var local = NewsLocalTimes.ToLocal(instant, TimeZone);
        StartDate = local.Date;
        StartTime = local.TimeOfDay;
    }

    /// <summary>Sets the end in the editor's time zone, to the minute.</summary>
    public void SetEnd(DateTimeOffset instant)
    {
        var local = NewsLocalTimes.ToLocal(instant, TimeZone);
        EndDate = local.Date;
        EndTime = local.TimeOfDay;
    }

    /// <summary>Whether the title or text differs from the stored one the edit is based on.</summary>
    internal bool HasTypedText => (StoryTitle, BodyEditor.Body) != (_stored?.Title, _stored?.Body);

    /// <summary>Shows the stored values of the story that is edited.</summary>
    internal void ShowStored(StoredStoryValues stored)
    {
        _stored = stored;
        Network = Networks.FirstOrDefault(network => network.NetworkId == stored.Network.NetworkId);
        Author = stored.Author;
        StoryTitle = stored.Title;
        BodyEditor.Body = stored.Body;
        Byline = stored.Byline;
        SetStart(stored.StartsAt);
        SetEnd(stored.EndsAt);
        HackingDifficulty = stored.HackingDifficulty;
    }

    /// <summary>
    /// After someone else saved the story, the typed values are kept and the next save is based on the version now
    /// stored, so saving again is a deliberate choice to replace that change. Values that were not typed are replaced by
    /// the stored ones, or the next save would undo a change of them that the user never saw, such as a story that was
    /// taken offline.
    /// </summary>
    /// <returns>Whether the stored title or text had changed.</returns>
    internal bool BaseOn(long version, StoredStoryValues latest)
    {
        var before = _stored;
        Version = version;
        _stored = latest;
        if (before is null)
        {
            return false;
        }

        if (Network?.NetworkId == before.Network.NetworkId)
        {
            Network = OfferNetwork(latest.Network);
        }

        if (Author?.CharacterId == before.Author.CharacterId)
        {
            Author = latest.Author;
        }

        if ((StoryTitle, BodyEditor.Body) == (before.Title, before.Body))
        {
            StoryTitle = latest.Title;
            BodyEditor.Body = latest.Body;
        }

        if (Byline == before.Byline)
        {
            Byline = latest.Byline;
        }

        if (IsShown(before.StartsAt, StartDate, StartTime))
        {
            SetStart(latest.StartsAt);
        }

        if (IsShown(before.EndsAt, EndDate, EndTime))
        {
            SetEnd(latest.EndsAt);
        }

        if (HackingDifficulty == before.HackingDifficulty)
        {
            HackingDifficulty = latest.HackingDifficulty;
        }

        return (latest.Title, latest.Body) != (before.Title, before.Body);
    }

    /// <summary>A story can be moved to a network that was disabled since, which the choices leave out.</summary>
    private NetworkChoice OfferNetwork(NetworkChoice network)
    {
        if (Networks.FirstOrDefault(offered => offered.NetworkId == network.NetworkId) is { } known)
        {
            return known;
        }

        Networks.Add(network);
        return network;
    }

    private bool IsShown(DateTimeOffset instant, DateTime? date, TimeSpan? time)
    {
        var local = NewsLocalTimes.ToLocal(instant, TimeZone);
        return (local.Date, local.TimeOfDay) == (date, time);
    }

    internal JsonElement CreateBody() =>
        IsEdit
            ? JsonSerializer.SerializeToElement(new
            {
                version = Version,
                networkId = Network?.NetworkId,
                authorId = Author?.CharacterId,
                title = StoryTitle,
                body = BodyEditor.Body,
                startsAt = StartsAt,
                endsAt = EndsAt,
                hackingDifficulty = (int)(HackingDifficulty ?? 0),
                byline = Byline
            }, JsonOptions)
            : JsonSerializer.SerializeToElement(new
            {
                storyId = StoryId,
                networkId = Network?.NetworkId,
                authorId = Author?.CharacterId,
                title = StoryTitle,
                body = BodyEditor.Body,
                startsAt = StartsAt,
                endsAt = EndsAt,
                hackingDifficulty = (int)(HackingDifficulty ?? 0)
            }, JsonOptions);

    private DateTimeOffset? StartsAt => InstantOf(_stored?.StartsAt, StartDate, StartTime);

    private DateTimeOffset? EndsAt => InstantOf(_stored?.EndsAt, EndDate, EndTime);

    /// <summary>
    /// A stored time that was not changed keeps its seconds, which the dialog does not show: without them, a story that
    /// was ended in its first minute would end when it starts, and the server would refuse every edit of it.
    /// </summary>
    private DateTimeOffset? InstantOf(DateTimeOffset? stored, DateTime? date, TimeSpan? time) =>
        stored is { } instant && IsShown(instant, date, time) ? instant : NewsLocalTimes.ToInstant(date, time, TimeZone);

    private protected override async Task<bool> SubmitAsync()
    {
        await BodyEditor.FinishPressesAsync();
        ErrorMessage = Network is null ? Translate("news.networkRequired")
            : Author is null ? Translate("news.authorRequired")
            : StartDate is null || StartTime is null || EndDate is null || EndTime is null ? Translate("news.timesRequired")
            : StartsAt is null || EndsAt is null ? Translate("news.invalidLocalTime")
            : !IsValidHackingDifficulty() ? Translate("errors.invalidHackingDifficulty")
            : null;
        return ErrorMessage is null && await _submit(this);
    }

    /// <summary>A whole number from the minimum up to the largest number the API accepts.</summary>
    private bool IsValidHackingDifficulty() =>
        HackingDifficulty is { } difficulty && difficulty >= Limits.MinimumHackingDifficulty &&
        difficulty <= MaximumHackingDifficulty && difficulty == decimal.Truncate(difficulty);

    private void SetValue<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        OnPropertyChanged(name);
    }

    private async Task SearchAsync()
    {
        SearchMessage = null;
        var found = await _search(SearchText);
        FoundCharacters.Clear();
        foreach (var character in found)
        {
            FoundCharacters.Add(character);
        }

        FoundCharacter = FoundCharacters.FirstOrDefault();
        SearchMessage = FoundCharacters.Count == 0 ? Translate("common.noResults") : null;
    }

    private void HandleSearchFailure(Exception exception)
    {
        Trace.TraceError("Character search failed: {0}", exception);
        SearchMessage = Translate("common.error");
    }

    private void HandleUnexpectedEditorFailure(Exception exception)
    {
        Trace.TraceError("Unhandled story editor exception: {0}", exception);
        ErrorMessage = Translate("common.error");
    }
}
