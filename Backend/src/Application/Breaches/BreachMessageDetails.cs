using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>An open message of a breached inbox, with its text and its attachments.</summary>
/// <param name="NodeId">The inbox that holds it.</param>
/// <param name="PlaceId">The message in this view of this inbox.</param>
/// <param name="Addresses">The sender's address in the Inbox view, the recipients' addresses in the Sent view.</param>
/// <param name="IsDecodingDue">Whether the hacker reads a protected message for the first time, so its text decodes.</param>
public sealed record BreachMessageDetails(
    Guid NodeId,
    Guid PlaceId,
    MailboxView View,
    string Title,
    IReadOnlyList<string> Addresses,
    DateTimeOffset SentAtUtc,
    bool IsHidden,
    IReadOnlyList<ContentBlock> BodyBlocks,
    IReadOnlyList<MailboxAttachment> Attachments,
    bool IsDecodingDue);
