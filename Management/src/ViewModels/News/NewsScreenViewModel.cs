using SciFiLarpNetwork.Management.ViewModels.Media;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Networks;
using SciFiLarpNetwork.Management.Api.News;
using SciFiLarpNetwork.Management.Api.Players;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <summary>
/// The news screen: one network's stories, those active at a chosen date and time or all of them, in pages, and the
/// selected story as players will see it. Times are shown and entered in the computer's time zone. Creating and
/// editing stories, putting back a text that a hacker changed, ending a story that a hacker planted, removing its
/// mark as fake, and changing the media library follow the actions the API advertises to administrators.
/// </summary>
public sealed class NewsScreenViewModel : ScreenViewModel
{
    private const string ConcurrentChangeCode = "errors.concurrentChange";
    private const string RestoreAction = "restore-news-story";
    private const string EndAction = "end-news-story";
    private const string RemoveFlagAction = "remove-fake-flag";
    private const string MarkSeparator = " · ";
    private readonly INewsDialogService _dialogs;
    private readonly string _newsHref;
    private readonly ScreenMedia _media;
    private readonly AsyncCommand _reloadCommand;
    private readonly AsyncCommand _openStoryCommand;
    private readonly AsyncCommand _filterCommand;
    private SirenEntity? _news;
    private SirenEntity? _story;
    private SirenEntity? _saved;
    private NewsCollectionProperties? _page;
    private NewsStoryDetailsProperties? _details;
    private NewsStoryListItem? _selectedStory;
    private NetworkChoice? _selectedNetwork;
    private bool _showAll;
    private DateTime? _activeAtDate;
    private TimeSpan? _activeAtTime;
    private int _listLoadGeneration;
    private int _detailLoadGeneration;

    public NewsScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        INewsDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string newsHref,
        TimeZoneInfo timeZone,
        TimeProvider timeProvider)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _newsHref = newsHref;
        TimeZone = timeZone;
        TimeProvider = timeProvider;
        _media = new ScreenMedia(apiClient, localizer, dialogs, apiBaseUrl, "news");
        var now = NewsLocalTimes.ToLocal(timeProvider.GetUtcNow(), timeZone);
        _activeAtDate = now.Date;
        _activeAtTime = now.TimeOfDay;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        _openStoryCommand = new AsyncCommand(() => RunAsync(() => OpenAsync(SelectedStory?.Href)), HandleUnexpectedFailure);
        _filterCommand = new AsyncCommand(() => RunAsync(() => LoadStoriesAsync(null)), HandleUnexpectedFailure);
        ApplyFilterCommand = new AsyncCommand(() => RunAsync(() => LoadStoriesAsync(null)), HandleUnexpectedFailure,
            () => !IsBusy && SelectedNetwork is not null);
        PreviousStoriesCommand = new AsyncCommand(
            () => RunAsync(() => LoadStoriesAsync(_news?.FindLinkHref(SirenRelations.Previous))),
            HandleUnexpectedFailure,
            () => !IsBusy && _news?.FindLinkHref(SirenRelations.Previous) is not null);
        NextStoriesCommand = new AsyncCommand(
            () => RunAsync(() => LoadStoriesAsync(_news?.FindLinkHref(SirenRelations.Next))),
            HandleUnexpectedFailure,
            () => !IsBusy && _news?.FindLinkHref(SirenRelations.Next) is not null);
        NewStoryCommand = new AsyncCommand(() => RunAsync(NewStoryAsync), HandleUnexpectedFailure,
            () => !IsBusy && _news?.FindAction("create-news-story") is not null);
        EditStoryCommand = new AsyncCommand(() => RunAsync(EditStoryAsync), HandleUnexpectedFailure,
            () => !IsBusy && _story?.FindAction("edit-news-story") is not null);
        PutTextBackCommand = new AsyncCommand(() => RunAsync(PutTextBackAsync), HandleUnexpectedFailure,
            () => !IsBusy && OffersPutTextBack);
        EndNowCommand = new AsyncCommand(() => RunAsync(EndNowAsync), HandleUnexpectedFailure, () => !IsBusy && OffersEndNow);
        RemoveFlagCommand = new AsyncCommand(() => RunAsync(RemoveFlagAsync), HandleUnexpectedFailure,
            () => !IsBusy && OffersRemoveFlag);
        OpenMediaLibraryCommand = new AsyncCommand(() => RunAsync(OpenMediaLibraryAsync), HandleUnexpectedFailure,
            () => !IsBusy && _news?.FindLinkHref(SirenRelations.Media) is not null);
    }

    public TimeZoneInfo TimeZone { get; }

    public TimeProvider TimeProvider { get; }

    public AsyncCommand ApplyFilterCommand { get; }

    public AsyncCommand PreviousStoriesCommand { get; }

    public AsyncCommand NextStoriesCommand { get; }

    public AsyncCommand NewStoryCommand { get; }

    public AsyncCommand EditStoryCommand { get; }

    public AsyncCommand PutTextBackCommand { get; }

    public AsyncCommand EndNowCommand { get; }

    public AsyncCommand RemoveFlagCommand { get; }

    public AsyncCommand OpenMediaLibraryCommand { get; }

    public ObservableCollection<NetworkChoice> Networks { get; } = [];

    public ObservableCollection<NewsStoryListItem> Stories { get; } = [];

    /// <summary>Choosing a network lists its stories.</summary>
    public NetworkChoice? SelectedNetwork
    {
        get => _selectedNetwork;
        set
        {
            if (_selectedNetwork == value)
            {
                return;
            }

            _selectedNetwork = value;
            OnPropertyChanged();
            NotifyCommandsChanged();
            if (value is not null)
            {
                _filterCommand.Execute(null);
            }
        }
    }

    /// <summary>Whether every story is listed, including scheduled and expired ones, instead of those active at a time.</summary>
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
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowActiveAt));
            if (SelectedNetwork is not null)
            {
                _filterCommand.Execute(null);
            }
        }
    }

    public bool ShowActiveAt
    {
        get => !ShowAll;
        set => ShowAll = !value;
    }

    public DateTime? ActiveAtDate
    {
        get => _activeAtDate;
        set
        {
            if (_activeAtDate == value)
            {
                return;
            }

            _activeAtDate = value;
            OnPropertyChanged();
        }
    }

    public TimeSpan? ActiveAtTime
    {
        get => _activeAtTime;
        set
        {
            if (_activeAtTime == value)
            {
                return;
            }

            _activeAtTime = value;
            OnPropertyChanged();
        }
    }

    public NewsStoryListItem? SelectedStory
    {
        get => _selectedStory;
        set
        {
            if (_selectedStory == value)
            {
                return;
            }

            _selectedStory = value;
            OnPropertyChanged();
            _openStoryCommand.Execute(null);
        }
    }

    public string StoryPage { get; private set; } = string.Empty;

    public bool HasDetails => _details is not null;

    public string DetailTitle => _details?.Title ?? string.Empty;

    public string DetailAuthor => _details is { } details
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.byAuthor"), DescribeAuthor(details.Author, details.Byline))
        : string.Empty;

    public string DetailNetwork => _details is { } details
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.onNetwork"), DescribeNetwork(details.Network))
        : string.Empty;

    public string DetailTimes => _details is { } details
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.fromTo"), FormatTime(details.StartsAtUtc), FormatTime(details.EndsAtUtc))
        : string.Empty;

    public string DetailStatus => _details is { } details ? StatusText(details.Status) : string.Empty;

    public string DetailHackingDifficulty => _details is { } details
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.difficultyValue"), details.HackingDifficulty)
        : string.Empty;

    public string DetailSaved => _details is { } details
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.savedBy"), details.SavedBy ?? "?", FormatTime(details.SavedAtUtc))
        : string.Empty;

    /// <summary>The story text as players will see it.</summary>
    public IReadOnlyList<ContentBlock> DetailPreview { get; private set; } = [];

    public bool IsPlanted => _details?.Planting is not null;

    public bool IsFlaggedAsFake => _details?.FakeFlag is not null;

    public bool HasHackMarks => IsPlanted || IsFlaggedAsFake || IsChangedByHacker;

    /// <summary>What hackers did to the story, and whether it is flagged as fake, in the words of the list.</summary>
    public string HackMarks => string.Join(MarkSeparator, HackMarksOf(IsPlanted, IsFlaggedAsFake, IsChangedByHacker));

    /// <summary>Who planted the story, and when.</summary>
    public string DetailPlantedBy => _details?.Planting is { } planting
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.plantedBy"), DescribeAuthor(planting.Hacker), FormatTime(planting.PlantedAtUtc))
        : string.Empty;

    public string DetailPlantingChallenge => _details?.Planting is { } planting
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.plantingChallenge"), planting.Difficulty, planting.HackerLevel)
        : string.Empty;

    /// <summary>Who flagged the story as fake, and when. Players never see it.</summary>
    public string DetailFlaggedBy => _details?.FakeFlag is { } flag
        ? string.Format(CultureInfo.CurrentCulture, Translate("news.flaggedBy"), DescribeAuthor(flag.FlaggedBy), FormatTime(flag.FlaggedAtUtc))
        : string.Empty;

    public bool OffersPutTextBack => _story?.FindAction(RestoreAction) is not null;

    public bool OffersEndNow => _story?.FindAction(EndAction) is not null;

    public bool OffersRemoveFlag => _story?.FindAction(RemoveFlagAction) is not null;

    public bool IsChangedByHacker => _details?.Hack is not null;

    /// <summary>Each hacker who changed the text, and when, the latest first.</summary>
    public IReadOnlyList<string> HackerChanges =>
        [
            .. (_details?.Hack?.Changes ?? []).Select(change => string.Format(CultureInfo.CurrentCulture,
                Translate("news.changedByOn"), DescribeAuthor(change.Hacker), FormatTime(change.ChangedAtUtc)))
        ];

    public string EarlierTitle => _details?.Hack?.EarlierTitle ?? string.Empty;

    /// <summary>The body from before the first hacker's change, as players saw it.</summary>
    public IReadOnlyList<ContentBlock> EarlierPreview { get; private set; } = [];

    public string NewsHeading => Translate("api.news");

    public string DetailsHeading => Translate("news.details");

    public string NetworkLabel => Translate("news.network");

    public string ActiveAtLabel => Translate("news.activeAtMode");

    public string AllLabel => Translate("news.allMode");

    public string ApplyFilterLabel => Translate("news.show");

    public string PreviousLabel => Translate("players.previousPage");

    public string NextLabel => Translate("players.nextPage");

    public string NewLabel => Translate("news.new");

    public string EditLabel => Translate("news.edit");

    public string ChangedByHackerLabel => Translate("news.changedByHacker");

    public string EarlierTextLabel => Translate("news.earlierText");

    public string PutTextBackLabel => Translate("news.putTextBack");

    public string EndNowLabel => Translate("news.endNow");

    public string RemoveFlagLabel => Translate("news.removeFlag");

    public string MediaLibraryLabel => Translate("media.library");

    public string TimeZoneText => string.Format(CultureInfo.CurrentCulture, Translate("news.timeZone"), TimeZone.DisplayName);

    public string? StoriesPlaceholder => SelectedNetwork is null && _page is not null ? Translate("news.chooseNetwork")
        : _page is not null && Stories.Count == 0 ? Translate(ShowAll ? "news.noStories" : "news.noActiveStories")
        : null;

    public bool HasStoriesPlaceholder => StoriesPlaceholder is not null;

    public string? DetailsPlaceholder => _details is null ? Translate("news.selectStory") : null;

    public bool HasDetailsPlaceholder => DetailsPlaceholder is not null;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        _news = await GetAsync(_newsHref);
        _page = SirenProperties.Read<NewsCollectionProperties>(_news.Properties);
        IsLoaded = true;
        CanWrite = _news.FindAction("create-news-story") is not null;
        await LoadNetworksAsync();
        await LoadStoriesAsync(null);
    });

    private protected override void OnLocaleChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(NewsHeading), nameof(DetailsHeading), nameof(NetworkLabel), nameof(ActiveAtLabel), nameof(AllLabel),
                     nameof(ApplyFilterLabel), nameof(PreviousLabel), nameof(NextLabel), nameof(NewLabel), nameof(EditLabel),
                     nameof(MediaLibraryLabel), nameof(TimeZoneText), nameof(ChangedByHackerLabel), nameof(EarlierTextLabel),
                     nameof(PutTextBackLabel), nameof(EndNowLabel), nameof(RemoveFlagLabel)
                 })
        {
            OnPropertyChanged(name);
        }

        RefreshDetails();
        _reloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        foreach (var command in new[]
                 {
                     ApplyFilterCommand, PreviousStoriesCommand, NextStoriesCommand, NewStoryCommand, EditStoryCommand,
                     PutTextBackCommand, EndNowCommand, RemoveFlagCommand, OpenMediaLibraryCommand
                 })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Lists every network, disabled ones included, so their stories can still be read. The network already chosen
    /// stays chosen; otherwise the default network, or else the first enabled one, is chosen.
    /// </summary>
    private async Task LoadNetworksAsync()
    {
        var catalog = await GetAsync(_news?.FindLinkHref(SirenRelations.Networks) ?? throw MissingAction());
        var all = await GetAsync(catalog.FindLinkHref(SirenRelations.WithDisabled) ?? throw MissingAction());
        var networks = (all.Entities ?? []).Select(entity => SirenProperties.Read<NetworkProperties>(entity.Properties)).ToArray();
        var chosenId = _selectedNetwork?.NetworkId
                       ?? networks.FirstOrDefault(network => network.IsDefault)?.NetworkId
                       ?? networks.FirstOrDefault(network => network.IsEnabled)?.NetworkId;
        ReplaceAll(Networks, networks.Select(network => new NetworkChoice(
            network.NetworkId,
            network.IsEnabled ? network.Name : $"{network.Name} {Translate("networks.disabledTag")}",
            network.IsEnabled)));
        _selectedNetwork = Networks.FirstOrDefault(network => network.NetworkId == chosenId);
        OnPropertyChanged(nameof(SelectedNetwork));
    }

    private async Task LoadStoriesAsync(string? href)
    {
        var generation = ++_listLoadGeneration;
        SirenEntity collection;
        if (href is not null)
        {
            collection = await GetAsync(href);
        }
        else if (SelectedNetwork is { } network)
        {
            var activeAt = ShowAll ? null : ActiveAt();
            if (!ShowAll && activeAt is null)
            {
                StatusMessage = Translate("news.invalidLocalTime");
                return;
            }

            var filter = _news?.FindAction("filter-news") ?? throw MissingAction();
            collection = await GetAsync(filter.ToQueryHref(new Dictionary<string, string?>
            {
                ["networkId"] = network.NetworkId.ToString("D"),
                ["activeAt"] = activeAt?.ToString("O", CultureInfo.InvariantCulture)
            }));
        }
        else
        {
            collection = await GetAsync(_newsHref);
        }

        if (generation != _listLoadGeneration)
        {
            return;
        }

        _news = collection;
        _page = SirenProperties.Read<NewsCollectionProperties>(collection.Properties);
        StoryPage = string.Format(CultureInfo.CurrentCulture, Translate("players.page"), _page.PageNumber, _page.PageCount, _page.TotalCount);
        OnPropertyChanged(nameof(StoryPage));
        var selectedId = SelectedStory?.StoryId;
        ReplaceAll(Stories, (collection.Entities ?? []).Select(ToListItem));
        _selectedStory = Stories.FirstOrDefault(item => item.StoryId == selectedId);
        OnPropertyChanged(nameof(SelectedStory));
        OnPropertyChanged(nameof(StoriesPlaceholder));
        OnPropertyChanged(nameof(HasStoriesPlaceholder));
        NotifyCommandsChanged();
    }

    /// <summary>
    /// The chosen date and time as an instant; with no time, the start of the day. <see langword="null"/> when no
    /// date is chosen or the time does not exist in this time zone.
    /// </summary>
    private DateTimeOffset? ActiveAt() => NewsLocalTimes.ToInstant(ActiveAtDate, ActiveAtTime ?? TimeSpan.Zero, TimeZone);

    private async Task OpenAsync(string? href)
    {
        var generation = ++_detailLoadGeneration;
        var resource = href is null ? null : await GetAsync(href);
        if (generation != _detailLoadGeneration)
        {
            return;
        }

        await ShowDetailsAsync(resource);
    }

    private async Task ShowDetailsAsync(SirenEntity? resource)
    {
        _story = resource;
        _details = resource is null ? null : SirenProperties.Read<NewsStoryDetailsProperties>(resource.Properties);
        if (resource is not null)
        {
            _media.Remember(resource);
        }

        RefreshDetails();
        NotifyCommandsChanged();
        if (_details is { } details && await _media.LoadPicturesAsync(details.Media.Select(media => media.MediaId), Locale))
        {
            RefreshDetails();
        }
    }

    private void RefreshDetails()
    {
        DetailPreview = _details is { } details ? _media.Preview(details.Body, Translate) : [];
        EarlierPreview = _details?.Hack is { } hack ? _media.Preview(hack.EarlierBody, Translate) : [];
        foreach (var name in new[]
                 {
                     nameof(HasDetails), nameof(DetailTitle), nameof(DetailAuthor), nameof(DetailNetwork), nameof(DetailTimes),
                     nameof(DetailStatus), nameof(DetailHackingDifficulty), nameof(DetailSaved), nameof(DetailPreview),
                     nameof(DetailsPlaceholder), nameof(HasDetailsPlaceholder), nameof(IsChangedByHacker), nameof(HackerChanges),
                     nameof(EarlierTitle), nameof(EarlierPreview), nameof(IsPlanted), nameof(HasHackMarks),
                     nameof(HackMarks), nameof(DetailPlantedBy),
                     nameof(DetailPlantingChallenge), nameof(OffersPutTextBack), nameof(OffersEndNow),
                     nameof(IsFlaggedAsFake), nameof(DetailFlaggedBy), nameof(OffersRemoveFlag)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private async Task NewStoryAsync()
    {
        var action = _news?.FindAction("create-news-story") ?? throw MissingAction();
        var editor = CreateEditor("news.newStory", null, action, null);
        editor.Network = editor.Networks.FirstOrDefault(network => network.NetworkId == SelectedNetwork?.NetworkId && network.IsEnabled);
        var start = TimeProvider.GetUtcNow();
        editor.SetStart(start);
        editor.SetEnd(start.AddDays(1));
        await _dialogs.ShowStoryEditorAsync(editor);
        await ShowSavedAsync(editor);
    }

    private async Task EditStoryAsync()
    {
        var action = _story?.FindAction("edit-news-story") ?? throw MissingAction();
        var details = _details ?? throw MissingAction();
        var editor = CreateEditor("news.editStory", details.Version, action, details.Network);
        editor.ShowStored(StoredValuesOf(details));
        await _dialogs.ShowStoryEditorAsync(editor);
        await ShowSavedAsync(editor);
    }

    /// <summary>The editor offers the enabled networks, and an edited story's own network even when it is disabled.</summary>
    private NewsEditorViewModel CreateEditor(string titleKey, long? version, SirenAction action, NewsNetworkProperties? current)
    {
        var page = _page ?? throw MissingAction();
        var networks = Networks.Where(network => network.IsEnabled || network.NetworkId == current?.NetworkId).ToArray();
        return new NewsEditorViewModel(
            Localizer,
            Locale,
            titleKey,
            new NewsEditorLimits(page.MaximumTitleLength, page.MaximumBodyLength, page.MaximumMediaPerStory, page.MinimumHackingDifficulty),
            TimeZone,
            networks,
            version,
            SearchCharactersAsync,
            () => _media.ChooseAsync(MediaHref, Locale),
            _media.Find,
            ids => _media.LoadPicturesAsync(ids, Locale),
            editor => SaveAsync(editor, action));
    }

    /// <summary>
    /// Saves the story. When someone else saved an edited story first, the dialog keeps the typed values, says so, and
    /// bases the next save on the version now stored. A new story has no version: it is saved again as new, with the
    /// same identifier. A hacker's change of the text is named, because saving other text would remove its mark too.
    /// </summary>
    private async Task<bool> SaveAsync(NewsEditorViewModel editor, SirenAction action)
    {
        try
        {
            _saved = await SubmitAsync(action, editor.CreateBody());
            return true;
        }
        catch (Exception failure) when (IsExpectedFailure(failure))
        {
            editor.ErrorMessage = Report(failure);
            if (failure is ManagementApiException { ErrorCode: ConcurrentChangeCode } && editor.IsEdit)
            {
                await BaseOnLatestAsync(editor, action.Href);
            }

            return false;
        }
    }

    private async Task BaseOnLatestAsync(NewsEditorViewModel editor, string href)
    {
        var resource = await GetAsync(href);
        _media.Remember(resource);
        var latest = SirenProperties.Read<NewsStoryDetailsProperties>(resource.Properties);
        var keepsTypedText = editor.HasTypedText;
        if (editor.BaseOn(latest.Version, StoredValuesOf(latest)) && latest.Hack is not null)
        {
            editor.ErrorMessage = Translate(keepsTypedText ? "news.hackedWhileTyping" : "news.hackedMeanwhile");
        }
    }

    private StoredStoryValues StoredValuesOf(NewsStoryDetailsProperties story) =>
        StoredStoryValues.Of(
            story,
            new NetworkChoice(story.Network.NetworkId, DescribeNetwork(story.Network), story.Network.IsEnabled),
            new CharacterChoice(story.Author.CharacterId, DescribeAuthor(story.Author)));

    /// <summary>After a save, lists the story's network and shows the saved story from the save's answer.</summary>
    private async Task ShowSavedAsync(NewsEditorViewModel editor)
    {
        if (!editor.IsSaved || _saved is not { } saved)
        {
            return;
        }

        _saved = null;
        var details = SirenProperties.Read<NewsStoryDetailsProperties>(saved.Properties);
        _selectedNetwork = Networks.FirstOrDefault(network => network.NetworkId == details.Network.NetworkId) ?? _selectedNetwork;
        OnPropertyChanged(nameof(SelectedNetwork));
        await LoadStoriesAsync(null);
        _selectedStory = Stories.FirstOrDefault(item => item.StoryId == details.StoryId);
        OnPropertyChanged(nameof(SelectedStory));
        ++_detailLoadGeneration;
        await ShowDetailsAsync(saved);
        StatusMessage = Translate("actions.completed");
    }

    /// <summary>Puts back the title and text from before hackers changed them.</summary>
    private Task PutTextBackAsync() =>
        ChangeShownStoryAsync(RestoreAction, "news.putTextBackConfirmation", PutTextBackLabel, "news.textPutBack");

    /// <summary>Takes a planted story offline before its time is over.</summary>
    private Task EndNowAsync() => ChangeShownStoryAsync(EndAction, "news.endNowConfirmation", EndNowLabel, "news.endedNow");

    /// <summary>Takes the mark as fake off a story; a character can set it again.</summary>
    private Task RemoveFlagAsync() =>
        ChangeShownStoryAsync(RemoveFlagAction, "news.removeFlagConfirmation", RemoveFlagLabel, "news.flagRemoved");

    /// <summary>
    /// Asks first, and then runs an action that needs no more than the story's version. When the story changed meanwhile,
    /// the list and the story are shown again so the user decides on what is there now.
    /// </summary>
    private async Task ChangeShownStoryAsync(string actionName, string questionKey, string confirmLabel, string doneKey)
    {
        var shown = _story ?? throw MissingAction();
        var action = shown.FindAction(actionName) ?? throw MissingAction();
        var details = _details ?? throw MissingAction();
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(CultureInfo.CurrentCulture, Translate(questionKey), details.Title),
            confirmLabel,
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        SirenEntity story;
        string messageKey;
        try
        {
            story = await SubmitAsync(action, JsonSerializer.SerializeToElement(new { version = details.Version }));
            messageKey = doneKey;
        }
        catch (ManagementApiException failure) when (failure.ErrorCode == ConcurrentChangeCode)
        {
            story = await GetAsync(shown.FindLinkHref("self") ?? throw MissingAction());
            messageKey = "news.changedMeanwhile";
        }

        var title = SirenProperties.Read<NewsStoryDetailsProperties>(story.Properties).Title;
        await ReportAndReloadStoriesAsync(string.Format(CultureInfo.CurrentCulture, Translate(messageKey), title));
        ++_detailLoadGeneration;
        await ShowDetailsAsync(story);
    }

    /// <summary>
    /// The list closes the story while it loads, which also clears the message, so the message is set again after it, and
    /// the caller shows the story after it.
    /// </summary>
    private Task ReportAndReloadStoriesAsync(string result) =>
        ReportAndReloadAsync(result, async () =>
        {
            await LoadStoriesAsync(_news?.FindLinkHref("self"));
            StatusMessage = result;
        }, "news.notReloaded");

    private async Task OpenMediaLibraryAsync()
    {
        await _media.BrowseAsync(MediaHref, Locale);
        RefreshDetails();
    }

    private string MediaHref => _news?.FindLinkHref(SirenRelations.Media) ?? throw MissingAction();

    private async Task<IReadOnlyList<CharacterChoice>> SearchCharactersAsync(string text)
    {
        var characters = await GetAsync(_news?.FindLinkHref(SirenRelations.Characters) ?? throw MissingAction());
        var search = characters.FindAction("search-characters") ?? throw MissingAction();
        var results = await GetAsync(search.ToQueryHref(new Dictionary<string, string?> { ["search"] = text }));
        return (results.Entities ?? [])
            .Select(entity => SirenProperties.Read<CharacterProperties>(entity.Properties))
            .Select(character => new CharacterChoice(
                character.CharacterId,
                $"#{character.Number} {character.Name} — {character.PlayerDisplayName}"))
            .ToArray();
    }

    private string DescribeAuthor(NewsCharacterProperties author) =>
        !author.IsKnown ? Translate("messages.unknownCharacter")
        : author.IsArchived ? $"#{author.Number} {author.Name} {Translate("characters.archivedTag")}"
        : $"#{author.Number} {author.Name}";

    /// <summary>A planted story's byline comes first, as players see it, and then its real author.</summary>
    private string DescribeAuthor(NewsCharacterProperties author, string? byline) =>
        byline is null ? DescribeAuthor(author) : $"{byline} ({DescribeAuthor(author)})";

    private string DescribeNetwork(NewsNetworkProperties network) =>
        !network.IsKnown ? Translate("news.unknownNetwork")
        : network.IsEnabled ? network.Name ?? string.Empty
        : $"{network.Name} {Translate("networks.disabledTag")}";

    private string StatusText(string status) =>
        status.ToUpperInvariant() switch
        {
            "SCHEDULED" => Translate("news.status.scheduled"),
            "ACTIVE" => Translate("news.status.active"),
            "EXPIRED" => Translate("news.status.expired"),
            _ => status
        };

    private string FormatTime(DateTimeOffset value) =>
        NewsLocalTimes.ToLocal(value, TimeZone).ToString("g", CultureInfo.CurrentCulture);

    private NewsStoryListItem ToListItem(SirenSubEntity entity)
    {
        var story = SirenProperties.Read<NewsStorySummaryProperties>(entity.Properties);
        var entry = string.Format(
            CultureInfo.CurrentCulture,
            Translate("news.listEntry"),
            FormatTime(story.StartsAtUtc),
            FormatTime(story.EndsAtUtc),
            story.Title,
            DescribeAuthor(story.Author, story.IsPlanted ? story.DisplayAuthor : null),
            StatusText(story.Status));
        return new NewsStoryListItem(
            story.StoryId,
            entity.Href ?? throw MissingAction(),
            string.Join(MarkSeparator, [entry, .. HackMarksOf(story.IsPlanted, story.IsFlaggedAsFake, story.IsChangedByHacker)]));
    }

    private IEnumerable<string> HackMarksOf(bool isPlanted, bool isFlaggedAsFake, bool isChangedByHacker)
    {
        if (isPlanted)
        {
            yield return Translate("news.planted");
        }

        if (isFlaggedAsFake)
        {
            yield return Translate("newsFeed.flaggedAsFake");
        }

        if (isChangedByHacker)
        {
            yield return ChangedByHackerLabel;
        }
    }
}
