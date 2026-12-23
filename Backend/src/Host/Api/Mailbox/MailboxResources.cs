using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>Builds the Siren representations of a character's mailbox (WEBFORM-33).</summary>
internal sealed class MailboxResources(string pathBase)
{
    private const string MailboxRoute = "/api/v1/device/mailbox";

    private string MailboxPath => $"{pathBase}{MailboxRoute}";

    public string SentMessagePath(Guid messageId) => $"{MailboxPath}/sent/{messageId:D}";

    public SirenEntity<SentMessageProperties> Sent(SentMessageReceipt receipt) =>
        new()
        {
            Class = ["sent-message"],
            Properties = new SentMessageProperties(receipt.MessageId, receipt.SentAtUtc),
            Links = [new SirenLink { Rel = ["item"], Href = SentMessagePath(receipt.MessageId) }]
        };

    public SirenEntity<ClosedMailboxRequestProperties> Closed(ClosedMessageRequest request) =>
        new()
        {
            Class = ["closed-request"],
            Properties = new ClosedMailboxRequestProperties(
                request.FirstResult is not null, request.FirstResult?.MessageId, request.FirstResult?.SentAtUtc),
            Links = [new SirenLink { Rel = ["up"], Href = MailboxPath }]
        };
}
