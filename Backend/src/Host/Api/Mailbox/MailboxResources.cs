using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.PlayerLive;
using SciFiLarpNetwork.Backend.Api.Storages;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>Builds the Siren representations of a character's mailbox (WEBFORM-33).</summary>
internal sealed class MailboxResources(IApplicationText text, string pathBase)
{
    private const string JsonType = "application/json";

    private const string MailboxRoute = "/api/v1/device/mailbox";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.Mailbox, MailboxRoute, "mailbox.title", RequiresInbox: true);

    private string MailboxPath => $"{pathBase}{MailboxRoute}";

    public string ViewPath(MailboxView view) => $"{MailboxPath}/{Segment(view)}";

    public string MessagePath(MailboxView view, Guid messageId) => $"{ViewPath(view)}/{messageId:D}";

    public string SentMessagePath(Guid messageId) => MessagePath(MailboxView.Sent, messageId);

    public SirenEntity<MailboxProperties> Mailbox(MailboxSummary summary) =>
        new()
        {
            Class = ["mailbox"],
            Properties = new MailboxProperties(summary.UnreadCount, summary.ProtectionLevel, MailboxRules.PageSize,
                MessageTexts.MaximumTitleLength,
                MessageTexts.MaximumBodyLength, MessageTexts.MaximumRecipients, MessageTexts.MaximumAttachments),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = MailboxPath },
                new SirenLink { Rel = [SirenRelations.MailboxInbox], Href = ViewPath(MailboxView.Inbox) },
                new SirenLink { Rel = [SirenRelations.MailboxSent], Href = ViewPath(MailboxView.Sent) },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" },
                new SirenLink { Rel = [SirenRelations.LiveUpdates], Href = $"{pathBase}{PlayerHub.Path}" }
            ],
            Actions =
            [
                SendAction(),
                RequestEncryptionAction(),
                .. new EncryptionActions(text).For("inbox", ViewPath(MailboxView.Inbox)),
                CloseAction()
            ]
        };

    public SirenEntity<MailboxPageProperties> Inbox(MailboxPage<ReceivedMessageSummary> page) =>
        Page(MailboxView.Inbox, page, message => new SirenSubEntity
        {
            Rel = ["item"],
            Class = ["received-message"],
            Href = MessagePath(MailboxView.Inbox, message.MessageId),
            Properties = SirenJson.ToElement(new ReceivedMessageSummaryProperties(
                message.MessageId, message.Title, message.Sender.Address, message.SentAtUtc, message.IsRead,
                message.EncryptionLevel))
        });

    public SirenEntity<MailboxPageProperties> Sent(MailboxPage<SentMessageSummary> page) =>
        Page(MailboxView.Sent, page, message => new SirenSubEntity
        {
            Rel = ["item"],
            Class = ["sent-message"],
            Href = MessagePath(MailboxView.Sent, message.MessageId),
            Properties = SirenJson.ToElement(new SentMessageSummaryProperties(
                message.MessageId, message.Title, message.RecipientAddresses, message.SentAtUtc,
                message.EncryptionLevel))
        });

    public SirenEntity<ReceivedMessageProperties> Received(ReceivedMessage message) =>
        new()
        {
            Class = ["received-message"],
            Properties = new ReceivedMessageProperties(message.MessageId, message.Title, message.Sender.Address,
                message.Sender.InboxName, message.SentAtUtc, message.IsRead, ContentBlockProperties.From(message.BodyBlocks),
                message.ReplyToMessageId, message.EncryptionLevel, message.LessProtectedCopy),
            Entities = Attachments(MailboxView.Inbox, message.MessageId, message.Attachments),
            Links = [new SirenLink { Rel = ["self"], Href = MessagePath(MailboxView.Inbox, message.MessageId) }, ViewLink(MailboxView.Inbox)],
            Actions =
            [
                ReadAction(message.MessageId),
                HideAction(MailboxView.Inbox, message.MessageId),
                SendAction("reply"),
                new ContactResources(text, pathBase).AddFromMessageAction(),
                SaveAction(MessagePath(MailboxView.Inbox, message.MessageId))
            ]
        };

    public SirenEntity<SentMessageDetailsProperties> SentDetails(SentMessage message) =>
        new()
        {
            Class = ["sent-message"],
            Properties = new SentMessageDetailsProperties(message.MessageId, message.Title, message.RecipientAddresses,
                message.SentAtUtc, ContentBlockProperties.From(message.BodyBlocks), message.ReplyToMessageId,
                message.EncryptionLevel, message.LessProtectedCopy),
            Entities = Attachments(MailboxView.Sent, message.MessageId, message.Attachments),
            Links = [new SirenLink { Rel = ["self"], Href = SentMessagePath(message.MessageId) }, ViewLink(MailboxView.Sent)],
            Actions = [HideAction(MailboxView.Sent, message.MessageId), SaveAction(SentMessagePath(message.MessageId))]
        };

    public SirenEntity<SavedStorageItemProperties> Saved(SavedStorageItem saved) =>
        new StorageResources(text, pathBase).Saved(saved, isFolder: false);

    public SirenEntity<MailboxProperties> Marked(MailboxSummary summary) => Mailbox(summary) with { Class = ["mailbox", "marked"] };

    public SirenEntity<SentMessageProperties> Sent(SentMessageReceipt receipt) =>
        new()
        {
            Class = ["sent-message"],
            Properties = new SentMessageProperties(receipt.MessageId, receipt.SentAtUtc),
            Links = [new SirenLink { Rel = ["item"], Href = SentMessagePath(receipt.MessageId) }, ViewLink(MailboxView.Sent)]
        };

    public SirenEntity<ClosedMailboxRequestProperties> Closed(ClosedMessageRequest request) =>
        Closed(request.FirstResult is not null, request.FirstResult?.MessageId, request.FirstResult?.SentAtUtc);

    public SirenEntity<ClosedMailboxRequestProperties> Closed(ClosedHideRequest request) => Closed(request.Hid, null, null);

    public SirenEntity<ClosedMailboxRequestProperties> Closed(ClosedInboxEncryption request) =>
        Closed(request.Encrypted, null, null);

    private SirenEntity<ClosedMailboxRequestProperties> Closed(bool succeeded, Guid? messageId, DateTimeOffset? sentAtUtc) =>
        new()
        {
            Class = ["closed-request"],
            Properties = new ClosedMailboxRequestProperties(succeeded, messageId, sentAtUtc),
            Links = [new SirenLink { Rel = [SirenRelations.Mailbox], Href = MailboxPath }]
        };

    private SirenEntity<MailboxPageProperties> Page<T>(MailboxView view, MailboxPage<T> page, Func<T, SirenSubEntity> entity) =>
        new()
        {
            Class = [Segment(view), "collection"],
            Properties = new MailboxPageProperties(page.PageNumber, page.PageCount, page.TotalCount),
            Entities = [.. page.Items.Select(entity)],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = PagePath(view, page.PageNumber) },
                .. page.PageNumber > 1 ? [new SirenLink { Rel = ["prev"], Href = PagePath(view, page.PageNumber - 1) }] : Array.Empty<SirenLink>(),
                .. page.PageNumber < page.PageCount ? [new SirenLink { Rel = ["next"], Href = PagePath(view, page.PageNumber + 1) }] : Array.Empty<SirenLink>(),
                new SirenLink { Rel = [SirenRelations.Mailbox], Href = MailboxPath }
            ]
        };

    private string PagePath(MailboxView view, int pageNumber) => $"{ViewPath(view)}?page={pageNumber}";

    private SirenLink ViewLink(MailboxView view) =>
        new() { Rel = [view == MailboxView.Inbox ? SirenRelations.MailboxInbox : SirenRelations.MailboxSent], Href = ViewPath(view) };

    private SirenAction SendAction(string name = "send-message") =>
        new()
        {
            Name = name,
            Href = ViewPath(MailboxView.Sent),
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(name == "reply" ? "mailbox.reply" : "mailbox.send"),
            Fields =
            [
                RequestIdField(),
                .. DraftFields(),
                new SirenField { Name = "encryptionRequestId", Type = "hidden" },
                new SirenField { Name = "attachmentLevels", Type = "hidden" }
            ]
        };

    /// <summary><b>Encrypt and send</b> asks for a helper with the draft as it is, new message or reply.</summary>
    private SirenAction RequestEncryptionAction() =>
        new()
        {
            Name = "request-message-encryption",
            Href = $"{MailboxPath}/encryption-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("encryption.encryptAndSend"),
            Fields = DraftFields()
        };

    private SirenField[] DraftFields() =>
    [
        new SirenField { Name = "addresses", Type = "text", Title = text.GetLocalizedText("messages.recipients") },
        new SirenField { Name = "toReplySender", Type = "checkbox" },
        new SirenField { Name = "title", Type = "text", Title = text.GetLocalizedText("messages.title") },
        new SirenField { Name = "body", Type = "text", Title = text.GetLocalizedText("messages.body") },
        new SirenField { Name = "replyToMessageId", Type = "hidden" },
        new SirenField { Name = "contacts", Type = "hidden" },
        new SirenField { Name = "attachmentFileIds", Type = "hidden", Title = text.GetLocalizedText("mailbox.attachments") }
    ];

    private SirenAction ReadAction(Guid messageId) =>
        new()
        {
            Name = "mark-read",
            Href = $"{MessagePath(MailboxView.Inbox, messageId)}/read",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("mailbox.markRead")
        };

    private SirenAction HideAction(MailboxView view, Guid messageId) =>
        new()
        {
            Name = "hide-message",
            Href = $"{MessagePath(view, messageId)}/hidden",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("mailbox.hide"),
            Fields = [RequestIdField()]
        };

    private IReadOnlyList<SirenSubEntity> Attachments(MailboxView view, Guid messageId,
        IReadOnlyList<MailboxAttachment> attachments) =>
    [
        .. attachments.Select(attachment => new SirenSubEntity
        {
            Rel = [SirenRelations.MailboxAttachment],
            Class = ["attachment"],
            Properties = SirenJson.ToElement(new MailboxAttachmentProperties(attachment.AttachmentId, attachment.Title,
                ContentBlockProperties.From(attachment.BodyBlocks))),
            Actions = [SaveAction($"{MessagePath(view, messageId)}/attachments/{attachment.AttachmentId:D}")]
        })
    ];

    /// <summary><b>Save to Storage</b> of a message or an attachment, at <paramref name="sourcePath"/>.</summary>
    private SirenAction SaveAction(string sourcePath) =>
        new()
        {
            Name = "save-to-storage",
            Href = $"{sourcePath}/saved-copies",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("storage.saveToStorage"),
            Fields = [RequestIdField(), new SirenField { Name = "acceptsLessProtectedCopy", Type = "checkbox" }]
        };

    private SirenAction CloseAction() =>
        new()
        {
            Name = "close-request",
            Href = $"{MailboxPath}/closed-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("common.close"),
            Fields = [RequestIdField(), new SirenField { Name = "action", Type = "text" }]
        };

    private static SirenField RequestIdField() => new() { Name = "requestId", Type = "hidden" };

    private static string Segment(MailboxView view) => view == MailboxView.Inbox ? "inbox" : "sent";
}
