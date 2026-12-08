namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>A character found by a search, with its inboxes.</summary>
public sealed record MessageCharacterChoice(Guid CharacterId, string DisplayName, IReadOnlyList<InboxChoice> Inboxes);
