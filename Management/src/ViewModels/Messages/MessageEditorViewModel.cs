using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.ContentBodies;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>
/// The message dialog, for a new message or a reply: find characters, choose the sender and the recipients, and write
/// the title and the Markdown text in the shared <see cref="ContentBodyEditor"/>. A sender or recipient is an inbox: a
/// character with more than one inbox shows an inbox choice. Each recipient shows, as it is chosen, why a message sent
/// now would not reach it; the message can still be sent. The message identifier is chosen once when the dialog opens,
/// so saving again after a failure never sends the message twice.
/// </summary>
public sealed class MessageEditorViewModel : CatalogEditorViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] DeliveryReasons = ["unknownInbox", "archivedCharacter", "closedInbox", "noCommonNetwork"];
    private readonly Func<string, Task<IReadOnlyList<MessageCharacterChoice>>> _search;
    private readonly Func<Guid, IReadOnlyList<Guid>, Task<IReadOnlyDictionary<Guid, string>>>? _checkDelivery;
    private readonly Func<MessageEditorViewModel, Task<bool>> _submit;
    private readonly AsyncCommand _checkDeliveryCommand;
    private string _searchText = string.Empty;
    private string? _searchMessage;
    private MessageCharacterChoice? _foundCharacter;
    private InboxChoice? _foundInbox;
    private InboxChoice? _sender;
    private MessageRecipientRowViewModel? _selectedRecipient;
    private string _messageTitle = string.Empty;
    private int _checkGeneration;

    /// <param name="limits">The most recipients, title characters, text characters, and media the API accepts.</param>
    /// <param name="replyToMessageId">The message this one replies to; <see langword="null"/> for a new message.</param>
    /// <param name="checkDelivery">
    /// Tells, for a sender inbox and recipient inboxes, each recipient's delivery: <c>delivered</c> or the reason it
    /// would not be; <see langword="null"/> when the API offers no check.
    /// </param>
    public MessageEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        MessageLimits limits,
        Guid? replyToMessageId,
        Func<string, Task<IReadOnlyList<MessageCharacterChoice>>> search,
        Func<Guid, IReadOnlyList<Guid>, Task<IReadOnlyDictionary<Guid, string>>>? checkDelivery,
        Func<Task<MediaChoice?>> chooseMedia,
        Func<Guid, MediaItem?> findMedia,
        Func<IReadOnlyCollection<Guid>, Task<bool>> loadPictures,
        Func<MessageEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Limits = limits;
        ReplyToMessageId = replyToMessageId;
        _search = search;
        _checkDelivery = checkDelivery;
        _submit = submit;
        _checkDeliveryCommand = new AsyncCommand(CheckDeliveryAsync, HandleUnexpectedEditorFailure);
        BodyEditor = new ContentBodyEditor(Translate, limits.MaximumBodyLength, limits.MaximumMediaPerMessage, chooseMedia,
            findMedia, loadPictures, HandleUnexpectedEditorFailure);
        SearchCommand = new AsyncCommand(SearchAsync, HandleSearchFailure, () => !string.IsNullOrWhiteSpace(SearchText));
        SetSenderCommand = new DelegateCommand(() => Sender = FoundInbox, () => FoundInbox is { IsOpen: true });
        AddRecipientCommand = new DelegateCommand(AddRecipient, () => FoundInbox is { } found && CanAdd(found));
        RemoveRecipientCommand = new DelegateCommand(RemoveRecipient, () => SelectedRecipient is not null);
        Recipients.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(RecipientCountText));
            AddRecipientCommand.NotifyCanExecuteChanged();
            _checkDeliveryCommand.Execute(null);
        };
    }

    /// <summary>Chosen when the dialog opens and sent with every try.</summary>
    public Guid MessageId { get; } = Guid.NewGuid();

    public Guid? ReplyToMessageId { get; }

    public MessageLimits Limits { get; }

    /// <summary>The message's text, toolbar, media and preview.</summary>
    public ContentBodyEditor BodyEditor { get; }

    public AsyncCommand SearchCommand { get; }

    public DelegateCommand SetSenderCommand { get; }

    public DelegateCommand AddRecipientCommand { get; }

    public DelegateCommand RemoveRecipientCommand { get; }

    public ObservableCollection<MessageCharacterChoice> FoundCharacters { get; } = [];

    /// <summary>The inboxes of the found character; the dialog shows a choice only when there is more than one.</summary>
    public ObservableCollection<InboxChoice> FoundInboxes { get; } = [];

    public bool HasManyFoundInboxes => FoundInboxes.Count > 1;

    public bool HasNoFoundInbox => FoundCharacter is not null && FoundInboxes.Count == 0;

    public ObservableCollection<MessageRecipientRowViewModel> Recipients { get; } = [];

    public int MaximumTitleLength => Limits.MaximumTitleLength;

    public string SearchLabel => Translate("roster.search");

    public string SearchButtonLabel => Translate("players.search");

    public string FoundCharactersLabel => Translate("messages.findCharacter");

    public string InboxLabel => Translate("messages.inbox");

    public string NoInboxMessage => Translate("messages.noInbox");

    public string SetSenderLabel => Translate("messages.setSender");

    public string AddRecipientLabel => Translate("messages.addRecipient");

    public string RemoveRecipientLabel => Translate("messages.removeRecipient");

    public string SenderLabel => Translate("messages.sender");

    public string RecipientsLabel => Translate("messages.recipients");

    public string MessageTitleLabel => Translate("messages.title");

    public string SenderText => Sender?.DisplayName ?? Translate("messages.noSender");

    public string RecipientCountText =>
        string.Format(CultureInfo.CurrentCulture, Translate("messages.recipientLimit"), Recipients.Count, Limits.MaximumRecipients);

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

    /// <summary>Choosing a found character lists its inboxes and picks the first one.</summary>
    public MessageCharacterChoice? FoundCharacter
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
            FoundInboxes.Clear();
            foreach (var inbox in value?.Inboxes ?? [])
            {
                FoundInboxes.Add(inbox);
            }

            OnPropertyChanged(nameof(HasManyFoundInboxes));
            OnPropertyChanged(nameof(HasNoFoundInbox));
            FoundInbox = FoundInboxes.FirstOrDefault();
        }
    }

    /// <summary>The found character's inbox that can be set as sender, when open, or added as recipient.</summary>
    public InboxChoice? FoundInbox
    {
        get => _foundInbox;
        set
        {
            if (_foundInbox == value)
            {
                return;
            }

            _foundInbox = value;
            OnPropertyChanged();
            SetSenderCommand.NotifyCanExecuteChanged();
            AddRecipientCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>The inbox the message is sent from; it must be open.</summary>
    public InboxChoice? Sender
    {
        get => _sender;
        set
        {
            if (_sender == value)
            {
                return;
            }

            _sender = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SenderText));
            _checkDeliveryCommand.Execute(null);
        }
    }

    public MessageRecipientRowViewModel? SelectedRecipient
    {
        get => _selectedRecipient;
        set
        {
            if (_selectedRecipient == value)
            {
                return;
            }

            _selectedRecipient = value;
            OnPropertyChanged();
            RemoveRecipientCommand.NotifyCanExecuteChanged();
        }
    }

    public string MessageTitle
    {
        get => _messageTitle;
        set
        {
            if (_messageTitle == value)
            {
                return;
            }

            _messageTitle = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Adds a recipient inbox unless it is already listed or the list is full.</summary>
    public void AddRecipient(InboxChoice recipient)
    {
        if (CanAdd(recipient))
        {
            Recipients.Add(new MessageRecipientRowViewModel(recipient));
        }
    }

    internal JsonElement CreateBody() =>
        JsonSerializer.SerializeToElement(
            new
            {
                messageId = MessageId,
                senderInboxId = Sender?.InboxId,
                recipientInboxIds = Recipients.Select(recipient => recipient.Inbox.InboxId).ToArray(),
                title = MessageTitle,
                body = BodyEditor.Body,
                replyToMessageId = ReplyToMessageId
            },
            JsonOptions);

    private protected override async Task<bool> SubmitAsync()
    {
        if (Sender is null)
        {
            ErrorMessage = Translate("messages.senderRequired");
            return false;
        }

        if (Recipients.Count == 0)
        {
            ErrorMessage = Translate("errors.noRecipients");
            return false;
        }

        await BodyEditor.FinishPressesAsync();
        return await _submit(this);
    }

    private bool CanAdd(InboxChoice recipient) =>
        Recipients.Count < Limits.MaximumRecipients && Recipients.All(listed => listed.Inbox.InboxId != recipient.InboxId);

    private void AddRecipient()
    {
        if (FoundInbox is { } found)
        {
            AddRecipient(found);
        }
    }

    /// <summary>
    /// Asks the API which recipients a message sent now would not reach. Only the newest answer is shown, so a slow
    /// answer for an earlier sender or recipient list cannot replace it; a failed check shows no warnings.
    /// </summary>
    private async Task CheckDeliveryAsync()
    {
        var generation = ++_checkGeneration;
        if (_checkDelivery is null || Sender is not { } sender || Recipients.Count == 0)
        {
            ShowDeliveries(new Dictionary<Guid, string>());
            return;
        }

        IReadOnlyDictionary<Guid, string> deliveries;
        try
        {
            deliveries = await _checkDelivery(sender.InboxId, [.. Recipients.Select(recipient => recipient.Inbox.InboxId)]);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            Trace.TraceWarning("The delivery check failed: {0}", failure);
            deliveries = new Dictionary<Guid, string>();
        }

        if (generation == _checkGeneration)
        {
            ShowDeliveries(deliveries);
        }
    }

    private void ShowDeliveries(IReadOnlyDictionary<Guid, string> deliveries)
    {
        foreach (var recipient in Recipients)
        {
            recipient.Warning = deliveries.GetValueOrDefault(recipient.Inbox.InboxId) switch
            {
                null or "delivered" => null,
                var reason when DeliveryReasons.Contains(reason) => Translate($"messages.delivery.{reason}"),
                _ => Translate("messages.notDelivered")
            };
        }
    }

    private void RemoveRecipient()
    {
        if (SelectedRecipient is { } selected)
        {
            Recipients.Remove(selected);
            SelectedRecipient = null;
        }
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

    private void HandleUnexpectedEditorFailure(Exception exception)
    {
        Trace.TraceError("Unhandled message editor exception: {0}", exception);
        ErrorMessage = Translate("common.error");
    }

    private void HandleSearchFailure(Exception exception)
    {
        Trace.TraceError("Character search failed: {0}", exception);
        SearchMessage = Translate("common.error");
    }
}
