using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Describes inboxes with their current address and character, so a renamed inbox shows its new name in every message.
/// </summary>
internal sealed class MessageInboxes(
    IReadOnlyDictionary<Guid, InboxDocument> inboxes,
    IReadOnlyDictionary<Guid, string> networkCodes,
    IReadOnlyDictionary<Guid, CharacterDocument> characters)
{
    public static async Task<MessageInboxes> LoadAsync(IQuerySession session, IEnumerable<Guid> inboxIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. inboxIds.Distinct()];
        var inboxes = ids.Length == 0
            ? new Dictionary<Guid, InboxDocument>()
            : (await session.LoadManyAsync<InboxDocument>(cancellationToken, ids)).ToDictionary(inbox => inbox.Id);
        Guid[] networkIds = [.. inboxes.Values.Select(inbox => inbox.NetworkId).Distinct()];
        Guid[] characterIds = [.. inboxes.Values.Select(inbox => inbox.CharacterId).Distinct()];
        var networks = networkIds.Length == 0
            ? new Dictionary<Guid, string>()
            : (await session.LoadManyAsync<NetworkDocument>(cancellationToken, networkIds))
            .ToDictionary(network => network.Id, network => network.Code);
        var characters = characterIds.Length == 0
            ? new Dictionary<Guid, CharacterDocument>()
            : (await session.LoadManyAsync<CharacterDocument>(cancellationToken, characterIds))
            .ToDictionary(character => character.Id);
        return new MessageInboxes(inboxes, networks, characters);
    }

    /// <param name="characterId">The character recorded with the message, used when the inbox cannot be found.</param>
    public MessageInbox Describe(Guid inboxId, Guid characterId)
    {
        var inbox = inboxes.GetValueOrDefault(inboxId);
        var address = inbox is not null && networkCodes.TryGetValue(inbox.NetworkId, out var code)
            ? InboxAddresses.Format(inbox.Name, code)
            : null;
        return new MessageInbox(inboxId, address, inbox?.IsOpen ?? false, DescribeCharacter(inbox?.CharacterId ?? characterId));
    }

    /// <summary>The inbox's current address and name, for players, who never learn its character.</summary>
    public (string Address, string Name) AddressAndName(Guid inboxId) =>
        inboxes.GetValueOrDefault(inboxId) is { } inbox && networkCodes.TryGetValue(inbox.NetworkId, out var code)
            ? (InboxAddresses.Format(inbox.Name, code), inbox.Name)
            : ("", "");

    private MessageCharacter DescribeCharacter(Guid characterId) =>
        characters.TryGetValue(characterId, out var character)
            ? new MessageCharacter(characterId, true, character.Number, character.Name, character.IsArchived)
            : new MessageCharacter(characterId, false, null, null, false);
}
