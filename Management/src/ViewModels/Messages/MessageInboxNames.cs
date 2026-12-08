using SciFiLarpNetwork.Management.Api.Messages;
using SciFiLarpNetwork.Management.Api.Players;

namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>
/// How the message screen and dialog name an inbox: <c>12 - Vex Tarn [#vex-tarn@core]</c>, the character's running
/// number and current name with the inbox address, and the localized archived tag when the character is archived.
/// </summary>
internal static class MessageInboxNames
{
    public static string Describe(MessageInboxProperties inbox, Func<string, string> translate) =>
        Describe(inbox.Character.IsKnown, inbox.Character.Number, inbox.Character.Name, inbox.Character.IsArchived, inbox.Address, translate);

    public static InboxChoice Choice(MessageInboxProperties inbox, Func<string, string> translate) =>
        new(inbox.InboxId, inbox.Character.CharacterId, inbox.Address, Describe(inbox, translate),
            Label(inbox.Address, inbox.IsOpen, translate), inbox.IsOpen);

    /// <param name="networkCodes">The code of every network, including disabled ones, by identifier.</param>
    public static MessageCharacterChoice Choice(
        CharacterProperties character,
        IReadOnlyDictionary<Guid, string> networkCodes,
        Func<string, string> translate) =>
        new(
            character.CharacterId,
            $"{character.Number} - {character.Name} — {character.PlayerDisplayName}",
            [
                .. character.Inboxes.Select(inbox =>
                {
                    var address = networkCodes.TryGetValue(inbox.NetworkId, out var code) ? $"#{inbox.Name}@{code}" : null;
                    return new InboxChoice(inbox.InboxId, character.CharacterId, address,
                        Describe(true, character.Number, character.Name, character.IsArchived, address, translate),
                        Label(address, inbox.IsOpen, translate), inbox.IsOpen);
                })
            ]);

    private static string Describe(bool isKnown, int? number, string? name, bool isArchived, string? address,
        Func<string, string> translate)
    {
        var character = !isKnown ? translate("messages.unknownCharacter") : $"{number} - {name}";
        var withAddress = address is null ? character : $"{character} [{address}]";
        return isKnown && isArchived ? $"{withAddress} {translate("characters.archivedTag")}" : withAddress;
    }

    private static string Label(string? address, bool isOpen, Func<string, string> translate) =>
        isOpen ? address ?? "?" : $"{address ?? "?"} {translate("messages.closedTag")}";
}
