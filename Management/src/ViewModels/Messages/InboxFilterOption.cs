namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>An entry of the inbox filter: one inbox, or every inbox of the character when <see cref="Inbox"/> is missing.</summary>
public sealed record InboxFilterOption(InboxChoice? Inbox, string DisplayName);
