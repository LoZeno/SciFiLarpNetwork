using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.Mailbox;

/// <summary>Rules for the mailbox of one inbox (WEBFORM-33).</summary>
public static class MailboxRules
{
    public const int PageSize = 20;

    private static readonly Guid MailboxNamespace = new("8f3a6d21-5b0c-4e7f-9a14-c2d8e6b0f357");

    /// <summary>The stream of an inbox's read and hidden marks.</summary>
    public static Guid MailboxId(Guid inboxId) => NameBasedIds.Create(MailboxNamespace, inboxId.ToString("D"));

    /// <summary>Names one message in one view of one inbox.</summary>
    public static string EntryId(Guid inboxId, MailboxView view, Guid messageId) =>
        $"{inboxId:N}/{(view == MailboxView.Inbox ? "in" : "out")}/{messageId:N}";
}
