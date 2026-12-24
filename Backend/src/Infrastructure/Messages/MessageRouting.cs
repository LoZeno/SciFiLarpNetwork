using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// Finds the sender and recipients of a message on the data as it is now, and decides each recipient's delivery with
/// <see cref="MessageDelivery"/>. It only reads: an inbox closed at the moment of sending may still get the message, as
/// it would had it been closed a moment later.
/// </summary>
internal sealed class MessageRouting(IQuerySession session, Guid? defaultNetworkId)
{
    public static async Task<MessageRouting> StartAsync(IQuerySession session, CancellationToken cancellationToken) =>
        new(session, await session.LoadDefaultNetworkIdAsync(cancellationToken));

    /// <summary>The sender inbox must exist, be open, and belong to a character that is not archived.</summary>
    public async Task<MessageResult<RoutedSender>> SenderAsync(Guid inboxId, CancellationToken cancellationToken)
    {
        var inbox = await session.LoadAsync<InboxDocument>(inboxId, cancellationToken);
        var character = inbox is null ? null : await session.LoadAsync<CharacterDocument>(inbox.CharacterId, cancellationToken);
        return (inbox, character) switch
        {
            (null, _) or (_, null) => MessageResults.Failure<RoutedSender>(MessageOutcome.UnknownInboxes, [inboxId]),
            (_, { IsArchived: true } archived) => MessageResults.Failure<RoutedSender>(MessageOutcome.ArchivedCharacters, [archived.Id]),
            ({ IsOpen: false }, _) => MessageResults.Failure<RoutedSender>(MessageOutcome.ClosedSenderInbox),
            var (open, owner) => MessageResults.Success(new RoutedSender(open, Networks(owner)))
        };
    }

    /// <summary>Routes chosen inboxes; every one must exist.</summary>
    public async Task<MessageResult<IReadOnlyList<RoutedRecipient>>> InboxesAsync(
        RoutedSender sender,
        IReadOnlyList<Guid> inboxIds,
        CancellationToken cancellationToken)
    {
        var inboxes = inboxIds.Count == 0
            ? []
            : (await session.LoadManyAsync<InboxDocument>(cancellationToken, inboxIds)).ToDictionary(inbox => inbox.Id);
        Guid[] unknown = [.. inboxIds.Where(id => !inboxes.ContainsKey(id))];
        if (unknown.Length > 0)
        {
            return MessageResults.Failure<IReadOnlyList<RoutedRecipient>>(MessageOutcome.UnknownInboxes, unknown);
        }

        return MessageResults.Success(await RouteInboxesAsync(sender, inboxIds, inboxes, cancellationToken));
    }

    /// <summary>
    /// Routes a player's resolved recipients in the order given. An inbox named more than once, by an address or
    /// directly, gets the message once. Inboxes are never removed, so an inbox identifier with no inbox can only be a
    /// bug elsewhere; it is left out rather than routed.
    /// </summary>
    public async Task<IReadOnlyList<RoutedRecipient>> TargetsAsync(
        RoutedSender sender,
        IReadOnlyList<RecipientTarget> targets,
        CancellationToken cancellationToken)
    {
        string[] addresses = [.. targets.Select(target => target.Address).OfType<string>()];
        Guid[] inboxIds = [.. targets.Select(target => target.InboxId).OfType<Guid>()];
        var byAddress = new Queue<RoutedRecipient>(addresses.Length == 0
            ? []
            : await AddressesAsync(sender, addresses, cancellationToken));
        var inboxes = inboxIds.Length == 0
            ? []
            : (await session.LoadManyAsync<InboxDocument>(cancellationToken, inboxIds.Distinct())).ToDictionary(inbox => inbox.Id);
        var byInbox = new Queue<RoutedRecipient>(
            await RouteInboxesAsync(sender, [.. inboxIds.Where(inboxes.ContainsKey)], inboxes, cancellationToken));
        var reached = new HashSet<Guid>();
        List<RoutedRecipient> routed = [];
        foreach (var target in targets)
        {
            if (target.InboxId is { } inboxId && !inboxes.ContainsKey(inboxId))
            {
                continue;
            }

            var next = target.InboxId is null ? byAddress.Dequeue() : byInbox.Dequeue();
            if (next.Recipient.InboxId is not { } id || reached.Add(id))
            {
                routed.Add(next);
            }
        }

        return routed;
    }

    private async Task<IReadOnlyList<RoutedRecipient>> RouteInboxesAsync(
        RoutedSender sender,
        IReadOnlyList<Guid> inboxIds,
        IReadOnlyDictionary<Guid, InboxDocument> inboxes,
        CancellationToken cancellationToken)
    {
        var codes = await NetworkCodesAsync(inboxes.Values.Select(inbox => inbox.NetworkId), cancellationToken);
        var characters = await CharactersAsync(inboxes.Values, cancellationToken);
        return
        [
            .. inboxIds.Select(id => inboxes[id]).Select(inbox =>
                Route(sender, inbox, InboxAddresses.Format(inbox.Name, codes.GetValueOrDefault(inbox.NetworkId, "")), characters))
        ];
    }

    /// <summary>Routes well-formed typed addresses; an address no inbox has is simply not delivered.</summary>
    public async Task<IReadOnlyList<RoutedRecipient>> AddressesAsync(
        RoutedSender sender,
        IReadOnlyList<string> addresses,
        CancellationToken cancellationToken)
    {
        var parsed = addresses.Select(Parse).ToArray();
        string[] codes = [.. parsed.Select(address => address.NetworkCode).Distinct()];
        var networkIds = (await session.Query<NetworkDocument>()
                .Where(network => codes.Contains(network.Code))
                .ToListAsync(cancellationToken))
            .ToDictionary(network => network.Code, network => network.Id);
        string?[] keys = [.. parsed.Select(address => NetworkNameKey(address, networkIds))];
        string[] knownKeys = [.. keys.OfType<string>().Distinct()];
        var inboxes = knownKeys.Length == 0
            ? new Dictionary<string, InboxDocument>()
            : (await session.Query<InboxDocument>()
                .Where(inbox => knownKeys.Contains(inbox.NetworkName))
                .ToListAsync(cancellationToken))
            .ToDictionary(inbox => inbox.NetworkName);
        var characters = await CharactersAsync(inboxes.Values, cancellationToken);
        return
        [
            .. addresses.Select((address, index) =>
                Route(sender, keys[index] is { } key ? inboxes.GetValueOrDefault(key) : null, address, characters))
        ];
    }

    private RoutedRecipient Route(
        RoutedSender sender,
        InboxDocument? inbox,
        string address,
        IReadOnlyDictionary<Guid, CharacterDocument> characters)
    {
        var character = inbox is null ? null : characters.GetValueOrDefault(inbox.CharacterId);
        var target = inbox is null || character is null
            ? null
            : new DeliveryTarget(inbox.IsOpen, character.IsArchived, Networks(character));
        var delivery = MessageDelivery.Decide(sender.Networks, target);
        return new RoutedRecipient(
            new MessageRecipient(address, target is null ? null : inbox!.Id, character?.Id, delivery == RecipientDelivery.Delivered),
            delivery);
    }

    private IReadOnlySet<Guid> Networks(CharacterDocument character) =>
        new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork).Held(defaultNetworkId);

    private static InboxAddress Parse(string address) =>
        InboxAddresses.TryParse(address, out var parsed)
            ? parsed
            : throw new ArgumentException($"'{address}' is not a well-formed inbox address.", nameof(address));

    private static string? NetworkNameKey(InboxAddress address, Dictionary<string, Guid> networkIds) =>
        networkIds.TryGetValue(address.NetworkCode, out var networkId)
            ? InboxDocument.NetworkNameKey(networkId, address.Name)
            : null;

    private async Task<IReadOnlyDictionary<Guid, string>> NetworkCodesAsync(IEnumerable<Guid> networkIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. networkIds.Distinct()];
        return ids.Length == 0
            ? new Dictionary<Guid, string>()
            : (await session.LoadManyAsync<NetworkDocument>(cancellationToken, ids)).ToDictionary(network => network.Id, network => network.Code);
    }

    private async Task<IReadOnlyDictionary<Guid, CharacterDocument>> CharactersAsync(IEnumerable<InboxDocument> inboxes,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. inboxes.Select(inbox => inbox.CharacterId).Distinct()];
        return ids.Length == 0
            ? new Dictionary<Guid, CharacterDocument>()
            : (await session.LoadManyAsync<CharacterDocument>(cancellationToken, ids)).ToDictionary(character => character.Id);
    }
}
