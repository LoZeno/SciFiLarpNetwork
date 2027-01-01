using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>A hacker in a breached network, and two of its inboxes, <c>#raven</c> and <c>#kael</c>, that write to each other.</summary>
internal sealed class BreachMessageTestData(AdministratorAuthenticationFactory factory)
{
    public const string Title = "Supply run";

    public const string Body = "Meet at the dock.";

    public BreachNodeTestData Nodes { get; } = new(factory);

    public NetworkSummary Network { get; private set; } = null!;

    public SignedInCharacter Hacker { get; private set; } = null!;

    public CharacterSummary Raven { get; private set; } = null!;

    public CharacterSummary Kael { get; private set; } = null!;

    public Guid RavenInbox => InboxOf(Raven);

    public Guid KaelInbox => InboxOf(Kael);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <param name="breach">Opens the network to the hacker; by default a hacking access of the network does.</param>
    public async Task StartAsync(Func<NetworkSummary, Task<SignedInCharacter>>? breach = null)
    {
        Network = await Nodes.Breaches.NetworkAsync(level: 0);
        Hacker = await (breach ?? (network => Nodes.Breaches.BreachedAsync(network)))(Network);
        Raven = await Nodes.TargetAsync(Network.NetworkId, "raven");
        Kael = await Nodes.TargetAsync(Network.NetworkId, "kael", name: "Kael Two");
    }

    public static Guid InboxOf(CharacterSummary character) => character.Inboxes.Single().InboxId;

    /// <summary>A message that is seen in the view of Raven's inbox: from Kael when received, to Kael when sent.</summary>
    public Task<Guid> MessageInAsync(MailboxView view, int level = 0, string body = Body, string title = Title,
        params MessageAttachment[] attachments) =>
        view == MailboxView.Inbox
            ? SendAsync(Kael, [Raven], level, body, title, attachments)
            : SendAsync(Raven, [Kael], level, body, title, attachments);

    /// <summary>Stores a message as an approved encryption sends it.</summary>
    public async Task<Guid> SendAsync(CharacterSummary sender, CharacterSummary[] recipients, int level = 0,
        string body = Body, string title = Title, MessageAttachment[]? attachments = null, Guid[]? mediaIds = null)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        var messageId = Guid.NewGuid();
        await using var session = Nodes.Storages.Store.LightweightSession();
        session.Events.StartStream<MessageDocument>(messageId, new MessageSent(messageId, InboxOf(sender),
            sender.CharacterId,
            [
                .. recipients.Select(recipient => new MessageRecipient($"#{recipient.Inboxes.Single().Name}@enemy",
                    InboxOf(recipient), recipient.CharacterId, IsDelivered: true))
            ],
            title, body, ReplyToMessageId: null, mediaIds ?? [], factory.Clock.GetUtcNow(), attachments ?? [], level));
        await session.SaveChangesAsync(Token);
        return messageId;
    }

    public static MessageAttachment Attachment(string title = "Dock map", string body = "Gate 4.") =>
        new(Guid.NewGuid(), Guid.NewGuid(), title, body);

    /// <summary>The owner hides the message from one view.</summary>
    public async Task HideAsync(Guid messageId, MailboxView view = MailboxView.Inbox, Guid? inboxId = null)
    {
        var inbox = inboxId ?? RavenInbox;
        var mailboxId = MailboxRules.MailboxId(inbox);
        await using var session = Nodes.Storages.Store.LightweightSession();
        session.Events.Append(mailboxId, new MailboxMessageHidden(mailboxId, inbox, messageId, view, factory.Clock.GetUtcNow()));
        await session.SaveChangesAsync(Token);
    }

    public Task SetInboxLevelAsync(int level)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        return Nodes.SetInboxAsync(Raven, level);
    }

    /// <summary>Gives Raven's inbox the level and opens it to the hacker, by a challenge when it has one.</summary>
    public async Task OpenInboxAsync(int level = 0)
    {
        if (level > 0)
        {
            await SetInboxLevelAsync(level);
            await Nodes.WinAsync(Hacker, RavenInbox);
        }
        else
        {
            await Nodes.OpenAsync(Hacker, RavenInbox);
        }
    }

    public Guid PlaceOf(Guid messageId, MailboxView view = MailboxView.Inbox, Guid? inboxId = null) =>
        MailboxRules.PlaceId(inboxId ?? RavenInbox, view, messageId);

    public Task HackAsync(Guid placeId) => Nodes.WinAsync(Hacker, placeId, "message");

    /// <summary>Starts the challenge of the message and gives up at once.</summary>
    public async Task FailAsync(Guid placeId)
    {
        var challenges = Nodes.Breaches.Challenges;
        using var response = await challenges.GiveUpAsync(Hacker,
            await challenges.StartedAsync(Hacker, placeId, target: "message"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async Task<ErrorSnapshot> ChallengeRefusalAsync(Guid placeId)
    {
        using var response = await Nodes.Breaches.Challenges.StartAsync(Hacker, placeId, target: "message");
        return await ErrorAsync(response);
    }

    public string ViewPath(MailboxView view, Guid? inboxId = null) =>
        $"{BreachNodeTestData.NodesPath}/{inboxId ?? RavenInbox:D}/messages/{(view == MailboxView.Inbox ? "inbox" : "sent")}";

    public string MessagePath(Guid placeId, Guid? inboxId = null) =>
        $"{BreachNodeTestData.NodesPath}/{inboxId ?? RavenInbox:D}/messages/{placeId:D}";

    public async Task<SirenDocument> ListAsync(MailboxView view = MailboxView.Inbox, int page = 1, Guid? inboxId = null)
    {
        using var response = await Nodes.Breaches.SendAsync(Hacker, HttpMethod.Get, $"{ViewPath(view, inboxId)}?page={page}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<JsonElement[]> RowsAsync(MailboxView view = MailboxView.Inbox, int page = 1, Guid? inboxId = null) =>
        [.. (await ListAsync(view, page, inboxId)).Entities().Select(entity => entity.GetProperty("properties"))];

    /// <returns>Whether each message of the view is hidden and locked, newest first.</returns>
    public async Task<(bool IsHidden, bool IsLocked)[]> MarksAsync(MailboxView view = MailboxView.Inbox, Guid? inboxId = null) =>
    [
        .. (await RowsAsync(view, inboxId: inboxId)).Select(row =>
            (row.GetProperty("isHidden").GetBoolean(), row.GetProperty("isLocked").GetBoolean()))
    ];

    public Task<HttpResponseMessage> SendOpenAsync(Guid placeId, Guid? inboxId = null) =>
        Nodes.Breaches.SendAsync(Hacker, HttpMethod.Post, $"{MessagePath(placeId, inboxId)}/open");

    public async Task<SirenDocument> OpenedAsync(Guid placeId, Guid? inboxId = null)
    {
        using var response = await SendOpenAsync(placeId, inboxId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<ErrorSnapshot> OpenRefusalAsync(Guid placeId, Guid? inboxId = null)
    {
        using var response = await SendOpenAsync(placeId, inboxId);
        return await ErrorAsync(response);
    }

    public async Task<bool> IsReadableAsync(Guid placeId, Guid? inboxId = null)
    {
        using var response = await SendOpenAsync(placeId, inboxId);
        return response.StatusCode == HttpStatusCode.OK;
    }

    public Task<HttpResponseMessage> SendCopyAsync(Guid placeId, Guid? attachmentId = null, Guid? requestId = null) =>
        Nodes.Breaches.SendAsync(Hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/copies",
            new { requestId = requestId ?? Guid.NewGuid(), source = "message", sourceId = placeId, attachmentId });

    public async Task ChooseDatapadAsync(string accessCode)
    {
        using var response = await Nodes.Breaches.SendAsync(Hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/datapad",
            new { accessCode });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public Task<object[]> EventsAsync() => Nodes.Breaches.EventsAsync(Hacker, Network);

    /// <summary>Makes the stored inbox one from before its levels were kept.</summary>
    public async Task ForgetInboxLevelsAsync()
    {
        var table = Nodes.Storages.Store.Options.FindOrResolveDocumentType(typeof(InboxDocument)).TableName.QualifiedName;
        await using var connection = new NpgsqlConnection(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("EventStore"));
        await connection.OpenAsync(Token);
        await using var forget = new NpgsqlCommand(
            $"UPDATE {table} SET data = data - 'LevelSteps' WHERE id = $1 AND data ? 'LevelSteps'", connection) // NOSONAR S2077: the table name comes from Marten
        {
            Parameters = { new NpgsqlParameter { Value = RavenInbox } }
        };
        Assert.Equal(1, await forget.ExecuteNonQueryAsync(Token));
    }
}
