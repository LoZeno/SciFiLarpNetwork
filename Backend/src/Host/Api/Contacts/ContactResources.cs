using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Domain.Contacts;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <summary>Builds the Siren representations of a character's contacts (WEBFORM-34).</summary>
internal sealed class ContactResources(IApplicationText text, string pathBase)
{
    private const string JsonType = "application/json";

    private const string ListRoute = "/api/v1/device/contacts";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.Contacts, ListRoute, "contacts.title", RequiresInbox: true);

    private string ListPath => $"{pathBase}{ListRoute}";

    public string ContactPath(Guid contactId) => $"{ListPath}/{contactId:D}";

    public SirenEntity<ContactCollectionProperties> List(IReadOnlyList<ContactSummary> contacts) =>
        new()
        {
            Class = ["contacts", "collection"],
            Properties = new ContactCollectionProperties(
                ContactRules.MaximumNameLength, ContactRules.MaximumNotesLength, ContactRules.MaximumContacts),
            Entities =
            [
                .. contacts.Select(contact => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["contact"],
                    Href = ContactPath(contact.ContactId),
                    Properties = SirenJson.ToElement(new ContactSummaryProperties(
                        contact.ContactId, contact.Name, contact.Address, contact.NotesText, contact.NotesFirstLine,
                        contact.Version, contact.LinkVersion))
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ListPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions = [AddAction(), PreviewAction(), CloseAction()]
        };

    public SirenEntity<ContactProperties> Details(ContactDetails contact) =>
        new()
        {
            Class = ["contact"],
            Properties = new ContactProperties(contact.ContactId, contact.Name, contact.Address, contact.Notes ?? "",
                ContentBlockProperties.From(contact.NotesBlocks), contact.Version, contact.LinkVersion),
            Links = [new SirenLink { Rel = ["self"], Href = ContactPath(contact.ContactId) }, ListLink()],
            Actions = contact.LinkVersion is null
                ? [.. ChangeActions(contact.ContactId), LinkAction(contact.ContactId)]
                : ChangeActions(contact.ContactId)
        };

    public SirenEntity<SavedContactProperties> Saved(SavedContact contact) =>
        new()
        {
            Class = ["saved-contact"],
            Properties = new SavedContactProperties(contact.ContactId, contact.Version),
            Links = [new SirenLink { Rel = ["item"], Href = ContactPath(contact.ContactId) }, ListLink()],
            Actions = ChangeActions(contact.ContactId)
        };

    public SirenEntity<SavedContactProperties> Removed(SavedContact contact) =>
        new()
        {
            Class = ["removed-contact"],
            Properties = new SavedContactProperties(contact.ContactId, contact.Version),
            Links = [ListLink()]
        };

    /// <param name="action">What the closed request was for; a contact it removed can no longer be changed.</param>
    public SirenEntity<ClosedContactRequestProperties> Closed(ContactAction action, ClosedContactRequest request) =>
        new()
        {
            Class = ["closed-request"],
            Properties = new ClosedContactRequestProperties(
                request.FirstResult is not null, request.FirstResult?.ContactId, request.FirstResult?.Version),
            Links = [ListLink()],
            Actions = request.FirstResult is { } contact && action != ContactAction.Remove ? ChangeActions(contact.ContactId) : []
        };

    public SirenEntity<ContentPreviewProperties> Preview(IReadOnlyList<ContentBlock> blocks) =>
        new()
        {
            Class = ["content-preview"],
            Properties = new ContentPreviewProperties(ContentBlockProperties.From(blocks)),
            Links = [ListLink()]
        };

    private SirenLink ListLink() => new() { Rel = [SirenRelations.Contacts], Href = ListPath };

    private SirenAction AddAction() =>
        new()
        {
            Name = "add-contact",
            Href = ListPath,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("contacts.add"),
            Fields = [RequestIdField(), .. ContactFields()]
        };

    public string FromMessagesPath => $"{ListPath}/from-messages";

    /// <summary><b>Add to contacts</b> on a received message, offered by the mailbox.</summary>
    public SirenAction AddFromMessageAction() =>
        new()
        {
            Name = "add-to-contacts",
            Href = FromMessagesPath,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("mailbox.addToContacts"),
            Fields =
            [
                RequestIdField(),
                new SirenField { Name = "messageId", Type = "hidden" },
                new SirenField { Name = "name", Type = "text", Title = text.GetLocalizedText("contacts.name") },
                new SirenField { Name = "notes", Type = "text", Title = text.GetLocalizedText("contacts.notes") }
            ]
        };

    private SirenAction LinkAction(Guid contactId) =>
        new()
        {
            Name = "link-contact",
            Href = $"{ContactPath(contactId)}/link",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("contacts.link"),
            Fields = [RequestIdField(), VersionField(), new SirenField { Name = "messageId", Type = "hidden" }]
        };

    private SirenAction[] ChangeActions(Guid contactId) => [EditAction(contactId), RemoveAction(contactId)];

    private SirenAction EditAction(Guid contactId) =>
        new()
        {
            Name = "edit-contact",
            Href = ContactPath(contactId),
            Method = "PUT",
            Type = JsonType,
            Title = text.GetLocalizedText("contacts.edit"),
            Fields = [RequestIdField(), VersionField(), .. ContactFields()]
        };

    private SirenAction RemoveAction(Guid contactId) =>
        new()
        {
            Name = "remove-contact",
            Href = ContactPath(contactId),
            Method = "DELETE",
            Type = JsonType,
            Title = text.GetLocalizedText("contacts.remove"),
            Fields = [RequestIdField(), VersionField()]
        };

    private SirenAction PreviewAction() =>
        new()
        {
            Name = "preview-notes",
            Href = $"{ListPath}/notes-preview",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("contentEditor.preview"),
            Fields = [new SirenField { Name = "text", Type = "text", Title = text.GetLocalizedText("contacts.notes") }]
        };

    private SirenAction CloseAction() =>
        new()
        {
            Name = "close-request",
            Href = $"{ListPath}/closed-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("common.close"),
            Fields = [RequestIdField(), new SirenField { Name = "action", Type = "text" }]
        };

    private SirenField[] ContactFields() =>
    [
        new SirenField { Name = "name", Type = "text", Title = text.GetLocalizedText("contacts.name") },
        new SirenField { Name = "address", Type = "text", Title = text.GetLocalizedText("contacts.address") },
        new SirenField { Name = "notes", Type = "text", Title = text.GetLocalizedText("contacts.notes") }
    ];

    private static SirenField RequestIdField() => new() { Name = "requestId", Type = "hidden" };

    private static SirenField VersionField() => new() { Name = "version", Type = "hidden" };
}
