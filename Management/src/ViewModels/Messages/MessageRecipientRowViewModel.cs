namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>A chosen recipient in the message dialog, with the reason a message sent now would not reach it.</summary>
public sealed class MessageRecipientRowViewModel(InboxChoice inbox) : ObservableViewModel
{
    private string? _warning;

    public InboxChoice Inbox { get; } = inbox;

    public string DisplayName => Inbox.DisplayName;

    /// <summary>Why the message would not be delivered; <see langword="null"/> when it would, or when it is not known.</summary>
    public string? Warning
    {
        get => _warning;
        internal set
        {
            if (_warning == value)
            {
                return;
            }

            _warning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasWarning));
        }
    }

    public bool HasWarning => Warning is not null;
}
