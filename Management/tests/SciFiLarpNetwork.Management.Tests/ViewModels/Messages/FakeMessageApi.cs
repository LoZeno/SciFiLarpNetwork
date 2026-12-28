using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Messages;

/// <summary>
/// In-memory messages, characters with inboxes, networks, and media that answer with the backend's Siren shapes. Each
/// character starts with one open inbox in the <c>core</c> network, named after it.
/// </summary>
internal sealed class FakeMessageApi : IManagementApiClient
{
    public const string MessagesHref = "/api/v1/messages";
    public const string CharactersHref = "/api/v1/characters";
    public const string NetworksHref = "/api/v1/networks";
    public const string AllNetworksHref = "/api/v1/networks?includeDisabled=true";
    public const string DeliveryCheckHref = "/api/v1/messages/delivery-check";
    public const string LiveHref = "/api/v1/messages/live";
    public const string MediaHref = "/api/v1/media";
    public static readonly byte[] PictureBytes = [1, 2, 3, 4, 5, 6, 7];
    public static readonly Guid KiraId = new("11111111-1111-1111-1111-111111111111");
    public static readonly Guid OdoId = new("22222222-2222-2222-2222-222222222222");
    public static readonly Guid JadeId = new("33333333-3333-3333-3333-333333333333");
    public static readonly Guid KiraInboxId = new("11111111-0000-0000-0000-000000000001");
    public static readonly Guid OdoInboxId = new("22222222-0000-0000-0000-000000000002");
    public static readonly Guid JadeInboxId = new("33333333-0000-0000-0000-000000000003");
    public static readonly Guid CoreNetworkId = new("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid RimNetworkId = new("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Origins = ["news", "datapads", "messages"];
    private static readonly string[] PictureTypes = ["image/png"];
    private static readonly string[] VideoTypes = ["video/mp4"];

    public bool CanWrite { get; init; } = true;

    public int MaximumRecipients { get; init; } = 200;

    /// <summary>Whether the message list links to the media library.</summary>
    public bool LinksMedia { get; init; } = true;

    public List<FakeMessage> Messages { get; } = [];

    public List<FakeMedia> Media { get; } = [];

    /// <summary>The name, origin, and file name of every upload, in order.</summary>
    public List<(string Name, string Origin, string FileName)> Uploads { get; } = [];

    public Dictionary<Guid, (int Number, string Name)> Characters { get; } = new()
    {
        [KiraId] = (1, "Kira"),
        [OdoId] = (2, "Odo"),
        [JadeId] = (3, "Jade")
    };

    public HashSet<Guid> ArchivedCharacters { get; } = [];

    public Dictionary<Guid, FakeInbox> Inboxes { get; } = new()
    {
        [KiraInboxId] = new FakeInbox(KiraId, CoreNetworkId, "kira"),
        [OdoInboxId] = new FakeInbox(OdoId, CoreNetworkId, "odo"),
        [JadeInboxId] = new FakeInbox(JadeId, CoreNetworkId, "jade")
    };

    /// <summary>Every network by code; <c>rim</c> is disabled and listed only with the disabled networks.</summary>
    public Dictionary<Guid, string> Networks { get; } = new()
    {
        [CoreNetworkId] = "core",
        [RimNetworkId] = "rim"
    };

    /// <summary>The reason a message would not reach an inbox, by inbox; every other inbox is reached.</summary>
    public Dictionary<Guid, string> Deliveries { get; } = [];

    /// <summary>The sender and recipient inboxes of every delivery check, in order; checks are not in <see cref="Submissions"/>.</summary>
    public List<(Guid Sender, Guid[] Recipients)> DeliveryChecks { get; } = [];

    public List<Submission> Submissions { get; } = [];

    /// <summary>Every message details address the screen opened, in order.</summary>
    public List<string> Openings { get; } = [];

    /// <summary>Every list address the screen loaded, in order.</summary>
    public List<string> ListLoads { get; } = [];

    /// <summary>The live updates address the screen listens to; <see langword="null"/> when it is not listening.</summary>
    public string? ListeningTo { get; private set; }

    /// <summary>How many times the screen started listening.</summary>
    public int ListenCount { get; private set; }

    /// <summary>When set, listening to live updates fails with it.</summary>
    public Exception? ListenFailure { get; init; }

    private MessageLiveHandlers? _handlers;

    /// <summary>While set, list loads wait until <see cref="ReleaseHeldLoads"/>, so a test can overlap them.</summary>
    public bool HoldListLoads { get; set; }

    private readonly List<(string Query, TaskCompletionSource<SirenEntity> Answer)> _heldLoads = [];

    /// <summary>When set, every list load that is not held fails with it.</summary>
    public Exception? ListFailure { get; set; }

    /// <summary>Answers the newest held list load, before the older ones.</summary>
    public void AnswerNewestHeldLoad()
    {
        var (query, answer) = _heldLoads[^1];
        _heldLoads.RemoveAt(_heldLoads.Count - 1);
        answer.SetResult(Collection(query));
    }

    /// <summary>Fails the newest held list load.</summary>
    public void FailNewestHeldLoad(Exception failure)
    {
        var (_, answer) = _heldLoads[^1];
        _heldLoads.RemoveAt(_heldLoads.Count - 1);
        answer.SetException(failure);
    }

    /// <summary>Stops holding list loads, then answers the held ones in the order they were made.</summary>
    public void ReleaseHeldLoads()
    {
        HoldListLoads = false;
        foreach (var (query, answer) in _heldLoads.ToArray())
        {
            answer.SetResult(Collection(query));
        }

        _heldLoads.Clear();
    }

    /// <summary>Plays the server announcing a sent message to the listening screen.</summary>
    public Task AnnounceAsync(FakeMessage message) =>
        _handlers?.OnMessageSent(new MessageSentNotice(
            message.Id,
            [.. message.RecipientInboxIds.Select(id => Inboxes[id].CharacterId).Distinct()],
            message.RecipientInboxIds,
            message.UndeliveredAddresses.Count > 0)) ?? Task.CompletedTask;

    /// <summary>Plays the live connection coming back after a network failure.</summary>
    public Task ReconnectAsync() => _handlers?.OnReconnected() ?? Task.CompletedTask;

    /// <summary>Plays the live connection dropping: still retrying, or stopped for good.</summary>
    public Task LoseConnectionAsync(bool stillRetrying) => _handlers?.OnConnectionLost(stillRetrying) ?? Task.CompletedTask;

    public Task<IAsyncDisposable> ListenForMessagesAsync(string apiBaseUrl, string href, MessageLiveHandlers handlers,
        CancellationToken cancellationToken = default)
    {
        if (ListenFailure is { } failure)
        {
            return Task.FromException<IAsyncDisposable>(failure);
        }

        ListenCount++;
        ListeningTo = href;
        _handlers = handlers;
        return Task.FromResult<IAsyncDisposable>(new Listening(this));
    }

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> Failures { get; } = [];

    public FakeMedia AddMedia(string name, bool isVideo)
    {
        var media = new FakeMedia(Guid.NewGuid(), name, isVideo ? "video/mp4" : "image/png", isVideo, isVideo ? 3 * 1024 * 1024 : 2048,
            new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero).AddMinutes(Media.Count), "messages");
        Media.Add(media);
        return media;
    }

    /// <summary>Adds a message from a sender inbox that reached every recipient inbox.</summary>
    public FakeMessage AddMessage(string title, Guid senderInboxId, params Guid[] recipientInboxIds) =>
        AddMessage(title, senderInboxId, recipientInboxIds, []);

    public FakeMessage AddMessage(string title, Guid senderInboxId, Guid[] recipientInboxIds, string[] undelivered)
    {
        var added = new FakeMessage(Guid.NewGuid(), senderInboxId, recipientInboxIds, title, $"Body of {title}",
            new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero).AddMinutes(Messages.Count), null, undelivered);
        Messages.Add(added);
        return added;
    }

    /// <summary>Adds another inbox to a character.</summary>
    public Guid AddInbox(Guid characterId, Guid networkId, string name, bool isOpen = true)
    {
        var inboxId = Guid.NewGuid();
        Inboxes[inboxId] = new FakeInbox(characterId, networkId, name, isOpen);
        return inboxId;
    }

    public string AddressOf(Guid inboxId) => $"#{Inboxes[inboxId].Name}@{Networks[Inboxes[inboxId].NetworkId]}";

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        var (path, query) = Split(href);
        if (path == MessagesHref)
        {
            ListLoads.Add(href);
            if (HoldListLoads)
            {
                var answer = new TaskCompletionSource<SirenEntity>();
                _heldLoads.Add((query, answer));
                return answer.Task;
            }

            return ListFailure is { } listFailure
                ? Task.FromException<SirenEntity>(listFailure)
                : Task.FromResult(Collection(query));
        }

        if (path == CharactersHref)
        {
            return Task.FromResult(CharacterCollection(query));
        }

        if (path == MediaHref)
        {
            return Task.FromResult(MediaCollection());
        }

        if (path == NetworksHref)
        {
            return Task.FromResult(NetworkCollection(query.Length > 0));
        }

        Openings.Add(href);
        var found = Messages.FirstOrDefault(message => path == Href(message));
        return found is null
            ? Task.FromException<SirenEntity>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound))
            : Task.FromResult(Details(found));
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        if (Failures.Remove(action.Name!, out var failure))
        {
            if (action.Name != "check-delivery")
            {
                Submissions.Add(new Submission(action.Name!, body?.GetRawText()));
            }

            return Task.FromException<SirenEntity>(failure);
        }

        var request = body!.Value;
        if (action.Name != "check-delivery")
        {
            Submissions.Add(new Submission(action.Name!, body?.GetRawText()));
        }
        else
        {
            Guid[] checkedInboxes = [.. request.GetProperty("recipientInboxIds").EnumerateArray().Select(id => id.GetGuid())];
            DeliveryChecks.Add((request.GetProperty("senderInboxId").GetGuid(), checkedInboxes));

            return Task.FromResult(DeliveryReport(checkedInboxes));
        }

        var messageId = request.GetProperty("messageId").GetGuid();
        var existing = Messages.FirstOrDefault(message => message.Id == messageId);
        if (existing is not null)
        {
            return Task.FromResult(Details(existing));
        }

        Guid[] recipients = [.. request.GetProperty("recipientInboxIds").EnumerateArray().Select(id => id.GetGuid())];
        var sent = new FakeMessage(
            messageId,
            request.GetProperty("senderInboxId").GetGuid(),
            [.. recipients.Where(id => !Deliveries.ContainsKey(id))],
            request.GetProperty("title").GetString()!,
            request.GetProperty("body").GetString()!,
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
            request.GetProperty("replyToMessageId").ValueKind == JsonValueKind.Null ? null : request.GetProperty("replyToMessageId").GetGuid(),
            [.. recipients.Where(Deliveries.ContainsKey).Select(AddressOf)]);
        Messages.Add(sent);
        return Task.FromResult(Details(sent));
    }

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(PictureBytes);

    public Task<SirenEntity> UploadFileActionAsync(string apiBaseUrl, SirenAction action, IReadOnlyDictionary<string, string> fields,
        UploadFile file, string locale, CancellationToken cancellationToken = default)
    {
        Uploads.Add((fields["name"], fields["origin"], file.FileName));
        var media = AddMedia(fields["name"], file.FileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(new SirenEntity { Class = ["media"], Properties = Json(MediaProperties(media)) });
    }

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.Messages], Href = MessagesHref, Title = "Messages" }]));

    /// <summary>
    /// The list newest first, 50 per page, of every message or of one character's or inbox's incoming messages, and
    /// optionally only those with an address they did not reach.
    /// </summary>
    private SirenEntity Collection(string query)
    {
        var parameters = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
        Guid? characterId = parameters.TryGetValue("characterId", out var id) && id.Length > 0 ? Guid.Parse(id) : null;
        Guid? inboxId = parameters.TryGetValue("inboxId", out var inboxText) && inboxText.Length > 0 ? Guid.Parse(inboxText) : null;
        var onlyUndelivered = parameters.TryGetValue("undelivered", out var undelivered) && undelivered == "true";
        var page = parameters.TryGetValue("page", out var number) ? int.Parse(number, System.Globalization.CultureInfo.InvariantCulture) : 1;
        var listed = Messages
            .Where(message => characterId is not { } character ||
                              message.RecipientInboxIds.Any(inbox => Inboxes.TryGetValue(inbox, out var found) && found.CharacterId == character))
            .Where(message => inboxId is not { } inbox || message.RecipientInboxIds.Contains(inbox))
            .Where(message => !onlyUndelivered || message.UndeliveredAddresses.Count > 0)
            .OrderByDescending(message => message.SentAtUtc)
            .ToArray();
        var pageCount = Math.Max(1, (listed.Length + 49) / 50);
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = PageHref(query, page) },
            new() { Rel = [SirenRelations.Characters], Href = CharactersHref },
            new() { Rel = [SirenRelations.Networks], Href = NetworksHref },
            new() { Rel = [SirenRelations.LiveUpdates], Href = LiveHref }
        };
        if (LinksMedia)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Media], Href = MediaHref });
        }

        if (page > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = PageHref(query, page - 1) });
        }

        if (page < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query, page + 1) });
        }

        return new SirenEntity
        {
            Class = ["message-collection"],
            Properties = Json(new
            {
                title = "Messages",
                description = "In-game messages",
                characterId,
                inboxId,
                onlyUndelivered,
                pageNumber = page,
                pageCount,
                totalCount = listed.Length,
                maximumRecipients = MaximumRecipients,
                maximumTitleLength = 128,
                maximumBodyLength = 10000,
                maximumMediaPerMessage = 10
            }),
            Entities = listed.Skip((page - 1) * 50).Take(50).Select(message => new SirenSubEntity
            {
                Rel = ["item"],
                Class = ["message"],
                Href = Href(message),
                Properties = Json(new
                {
                    messageId = message.Id,
                    sender = Inbox(message.SenderInboxId),
                    recipientCount = message.RecipientInboxIds.Count + message.UndeliveredAddresses.Count,
                    undeliveredCount = message.UndeliveredAddresses.Count,
                    title = message.Title,
                    sentAtUtc = message.SentAtUtc,
                    replyToMessageId = message.ReplyToMessageId
                })
            }).ToArray(),
            Links = links,
            Actions =
            [
                new SirenAction
                {
                    Name = "filter-messages",
                    Href = MessagesHref,
                    Method = "GET",
                    Fields =
                    [
                        new SirenField { Name = "characterId", Type = "hidden" },
                        new SirenField { Name = "inboxId", Type = "hidden" },
                        new SirenField { Name = "undelivered", Type = "checkbox" }
                    ]
                },
                .. CanWrite ? [SendAction("send-message"), CheckDeliveryAction()] : Array.Empty<SirenAction>()
            ]
        };
    }

    private SirenEntity Details(FakeMessage message)
    {
        var source = message.ReplyToMessageId is { } sourceId ? Messages.FirstOrDefault(candidate => candidate.Id == sourceId) : null;
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = Href(message) },
            new() { Rel = ["collection"], Href = MessagesHref },
            new() { Rel = [SirenRelations.Media], Href = MediaHref }
        };
        if (source is not null)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.ReplySource], Href = Href(source) });
        }

        return new SirenEntity
        {
            Class = ["message"],
            Properties = Json(new
            {
                messageId = message.Id,
                sender = Inbox(message.SenderInboxId),
                recipients = message.RecipientInboxIds
                    .Select(inboxId => (object)new { address = AddressOrUnknown(inboxId), isDelivered = true, inbox = Inbox(inboxId) })
                    .Concat(message.UndeliveredAddresses.Select(address => (object)new { address, isDelivered = false }))
                    .ToArray(),
                title = message.Title,
                body = message.Body,
                sentAtUtc = message.SentAtUtc,
                sentBy = message.SentByPlayer ? null : "local-admin",
                replyTo = source is null ? null : new { messageId = source.Id, title = source.Title },
                media = UsedMedia(message).Select(MediaProperties).ToArray(),
                sentByPlayer = message.SentByPlayer,
                encryptionLevel = message.EncryptionLevel,
                attachments = message.AttachmentList
                    .Select(attachment => new { attachmentId = Guid.NewGuid(), title = attachment.Title, body = attachment.Body })
                    .ToArray()
            }),
            Entities = [.. UsedMedia(message).Select(MediaEntity)],
            Links = links,
            Actions = CanWrite ? [SendAction("reply-to-message"), CheckDeliveryAction()] : null
        };
    }

    private FakeMedia[] UsedMedia(FakeMessage message) =>
        [
            .. Media.Where(item => message.AttachmentList.Select(attachment => attachment.Body).Prepend(message.Body)
                .Any(body => body.Contains(item.Id.ToString("D"), StringComparison.Ordinal)))
        ];

    private SirenEntity MediaCollection() =>
        new()
        {
            Class = ["media-collection"],
            Properties = Json(new
            {
                title = "Media library",
                description = "Pictures and videos",
                origin = (string?)null,
                origins = Origins,
                maximumPictureByteCount = 5L * 1024 * 1024,
                maximumVideoByteCount = 100L * 1024 * 1024,
                maximumPixelDimension = 4096,
                maximumNameLength = 128,
                pictureMediaTypes = PictureTypes,
                videoMediaTypes = VideoTypes
            }),
            Entities = [.. Media.Select(MediaEntity)],
            Links = [new SirenLink { Rel = ["self"], Href = MediaHref }],
            Actions = [new SirenAction { Name = "upload-media", Href = MediaHref, Method = "POST", Type = "multipart/form-data" }]
        };

    private static SirenSubEntity MediaEntity(FakeMedia media) =>
        new()
        {
            Rel = ["item"],
            Class = ["media"],
            Properties = Json(MediaProperties(media)),
            Links = [new SirenLink { Rel = [SirenRelations.MediaContent], Href = $"{MediaHref}/{media.Id:D}/content" }]
        };

    private static object MediaProperties(FakeMedia media) =>
        new
        {
            mediaId = media.Id,
            name = media.Name,
            origin = media.Origin,
            mediaType = media.MediaType,
            kind = media.IsVideo ? "video" : "picture",
            byteCount = media.ByteCount,
            width = media.IsVideo ? (int?)null : 640,
            height = media.IsVideo ? (int?)null : 480,
            uploadedAtUtc = media.UploadedAt,
            uploadedBy = "local-admin"
        };

    private object Inbox(Guid inboxId) =>
        Inboxes.TryGetValue(inboxId, out var inbox)
            ? new { inboxId, address = (string?)AddressOf(inboxId), isOpen = inbox.IsOpen, character = Character(inbox.CharacterId) }
            : new { inboxId, address = (string?)null, isOpen = false, character = Character(Guid.Empty) };

    private string AddressOrUnknown(Guid inboxId) => Inboxes.ContainsKey(inboxId) ? AddressOf(inboxId) : "#gone@core";

    private SirenEntity DeliveryReport(Guid[] recipients) =>
        new()
        {
            Class = ["delivery-report"],
            Properties = Json(new
            {
                recipients = recipients
                    .Select(inboxId => new { inboxId, delivery = Deliveries.GetValueOrDefault(inboxId, "delivered") })
                    .ToArray()
            })
        };

    private SirenEntity NetworkCollection(bool withDisabled) =>
        new()
        {
            Class = ["network-collection"],
            Properties = Json(new { title = "Networks" }),
            Entities =
            [
                .. Networks
                    .Where(network => withDisabled || network.Key != RimNetworkId)
                    .Select(network => new SirenSubEntity
                    {
                        Rel = ["item"],
                        Properties = Json(new
                        {
                            networkId = network.Key,
                            code = network.Value,
                            name = network.Value,
                            theme = "blue",
                            isEnabled = network.Key != RimNetworkId,
                            isDefault = network.Key == CoreNetworkId,
                            version = 1
                        })
                    })
            ],
            Links = [new SirenLink { Rel = [SirenRelations.WithDisabled], Href = AllNetworksHref }]
        };

    private object Character(Guid characterId) =>
        Characters.TryGetValue(characterId, out var character)
            ? new { characterId, isKnown = true, number = (int?)character.Number, name = (string?)character.Name, isArchived = ArchivedCharacters.Contains(characterId) }
            : new { characterId, isKnown = false, number = (int?)null, name = (string?)null, isArchived = false };

    private SirenEntity CharacterCollection(string query)
    {
        var search = Uri.UnescapeDataString(query.StartsWith("search=", StringComparison.Ordinal) ? query["search=".Length..] : string.Empty);
        return new SirenEntity
        {
            Class = ["character-collection"],
            Properties = Json(new { title = "Characters" }),
            Entities = Characters
                .Where(character => search.Length > 0 && character.Value.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(character => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = $"{CharactersHref}/{character.Key:D}",
                    Properties = Json(new
                    {
                        characterId = character.Key,
                        number = character.Value.Number,
                        playerId = Guid.Empty,
                        playerDisplayName = "Ann",
                        name = character.Value.Name,
                        experiencePoints = 0,
                        status = "active",
                        qrIdentifier = "qr",
                        stats = Array.Empty<object>(),
                        kind = "pc",
                        hasDefaultNetwork = true,
                        networkIds = Array.Empty<Guid>(),
                        inboxes = Inboxes
                            .Where(inbox => inbox.Value.CharacterId == character.Key)
                            .Select(inbox => new { inboxId = inbox.Key, networkId = inbox.Value.NetworkId, name = inbox.Value.Name, isOpen = inbox.Value.IsOpen })
                            .ToArray(),
                        isArchived = ArchivedCharacters.Contains(character.Key),
                        version = 1
                    })
                })
                .ToArray(),
            Actions =
            [
                new SirenAction
                {
                    Name = "search-characters",
                    Href = CharactersHref,
                    Method = "GET",
                    Fields = [new SirenField { Name = "search", Type = "text" }]
                }
            ]
        };
    }

    private static SirenAction SendAction(string name) =>
        new() { Name = name, Href = MessagesHref, Method = "POST", Type = "application/json" };

    private static SirenAction CheckDeliveryAction() =>
        new() { Name = "check-delivery", Href = DeliveryCheckHref, Method = "POST", Type = "application/json" };

    /// <summary>The page address with the same filter as <paramref name="query"/>.</summary>
    private static string PageHref(string query, int page)
    {
        var parameters = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => !pair.StartsWith("page=", StringComparison.Ordinal) && !pair.EndsWith('='))
            .ToList();
        if (page > 1)
        {
            parameters.Add($"page={page}");
        }

        return parameters.Count == 0 ? MessagesHref : $"{MessagesHref}?{string.Join('&', parameters)}";
    }

    private static string Href(FakeMessage message) => $"{MessagesHref}/{message.Id:D}";

    private static (string Path, string Query) Split(string href)
    {
        var index = href.IndexOf('?', StringComparison.Ordinal);
        return index < 0 ? (href, string.Empty) : (href[..index], href[(index + 1)..]);
    }

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);

    private sealed class Listening(FakeMessageApi api) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            api.ListeningTo = null;
            api._handlers = null;
            return ValueTask.CompletedTask;
        }
    }
}
