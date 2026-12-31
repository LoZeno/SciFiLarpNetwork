using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Mailbox;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Builds the Siren representations of the messages of a breached inbox (WEBFORM-12).</summary>
/// <param name="showsLevels">Whether hackers see the levels of locks as numbers.</param>
internal sealed class BreachMessageResources(IApplicationText text, string pathBase, bool showsLevels)
{
    private readonly BreachActions actions = new(text);

    private string BreachPath => $"{new DeviceResources(text, pathBase).DevicePath}/breach";

    public SirenEntity<BreachMessagePageProperties> Page(BreachMessagePage page) =>
        new()
        {
            Class = ["breach-messages", BreachMessageViews.Segment(page.View), "collection"],
            Properties = new BreachMessagePageProperties(page.NodeId, page.Label, page.PageNumber, page.PageCount,
                page.TotalCount),
            Entities =
            [
                .. page.Messages.Select(message => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["breach-message"],
                    Properties = SirenJson.ToElement(new BreachMessageProperties(message.PlaceId, message.Title,
                        message.Addresses, message.SentAtUtc, message.IsHidden, message.IsLocked,
                        showsLevels && message.IsLocked ? message.Level : null)),
                    Actions = message.IsLocked
                        ? null
                        : [actions.Post("open-message", $"{MessagePath(page.NodeId, message.PlaceId)}/open", "breach.openMessage")]
                })
            ],
            Links =
            [
                PageLink("self", page, page.PageNumber),
                .. page.PageNumber > 1 ? [PageLink("prev", page, page.PageNumber - 1)] : Array.Empty<SirenLink>(),
                .. page.PageNumber < page.PageCount ? [PageLink("next", page, page.PageNumber + 1)] : Array.Empty<SirenLink>(),
                .. BreachMessageViews.Links($"{BreachPath}/nodes/{page.NodeId:D}"),
                new SirenLink { Rel = [SirenRelations.BreachNodes], Href = $"{BreachPath}/nodes" },
                new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath }
            ]
        };

    /// <remarks>It has no address of its own to read again: every reading goes through <c>open-message</c>.</remarks>
    public SirenEntity<OpenBreachMessageProperties> OpenMessage(BreachMessageDetails message) =>
        new()
        {
            Class = ["breach-message"],
            Properties = new OpenBreachMessageProperties(message.PlaceId, message.Title, message.Addresses, message.SentAtUtc,
                message.IsHidden, ContentBlockProperties.From(message.BodyBlocks)),
            Entities =
            [
                .. message.Attachments.Select(attachment => new SirenSubEntity
                {
                    Rel = [SirenRelations.MailboxAttachment],
                    Class = ["attachment"],
                    Properties = SirenJson.ToElement(new MailboxAttachmentProperties(attachment.AttachmentId,
                        attachment.Title, ContentBlockProperties.From(attachment.BodyBlocks))),
                    Actions =
                    [
                        actions.CopyToDatapad(BreachPath, HackingTarget.Message, message.PlaceId, attachment.AttachmentId)
                    ]
                })
            ],
            Links =
            [
                .. BreachMessageViews.Links($"{BreachPath}/nodes/{message.NodeId:D}"),
                new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath },
                new SirenLink { Rel = [SirenRelations.MediaContent], Href = $"{BreachPath}/media/{{mediaId}}/content" }
            ],
            Actions =
            [
                actions.CopyToDatapad(BreachPath, HackingTarget.Message, message.PlaceId),
                .. message.IsDecodingDue
                    ? [actions.MarkDecoded(MessagePath(message.NodeId, message.PlaceId))]
                    : Array.Empty<SirenAction>()
            ]
        };

    private string MessagePath(Guid nodeId, Guid placeId) => $"{BreachPath}/nodes/{nodeId:D}/messages/{placeId:D}";

    private SirenLink PageLink(string relation, BreachMessagePage page, int pageNumber) =>
        new()
        {
            Rel = [relation],
            Href = $"{BreachPath}/nodes/{page.NodeId:D}/messages/{BreachMessageViews.Segment(page.View)}?page={pageNumber}"
        };
}
