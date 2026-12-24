using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Application.Messages;

public static class MessageDraftValidator
{
    /// <summary>Checks the rules that need no stored data.</summary>
    /// <returns><see langword="null"/> when the draft is valid; otherwise the outcome of the first failed check.</returns>
    public static MessageOutcome? Validate(MessageDraft draft) =>
        Validate(draft.MessageId, draft.Title, draft.Body, draft.DistinctRecipientInboxIds.Count);

    /// <summary>Checks that a delivery check names recipients within the limit a message can have.</summary>
    /// <returns><see langword="null"/> when the check is valid; otherwise the outcome of the failed check.</returns>
    public static MessageOutcome? Validate(DeliveryCheck check) => ValidateRecipientCount(check.DistinctRecipientInboxIds.Count);

    /// <inheritdoc cref="Validate(MessageDraft)"/>
    /// <remarks>Malformed addresses are reported by <see cref="MalformedAddresses"/> after these checks.</remarks>
    public static MessageOutcome? Validate(PlayerMessageDraft draft) =>
        draft is { ToReplySender: true, ReplyToMessageId: null }
            ? MessageOutcome.UnknownReplySource
            : ValidateTexts(draft.Title, draft.Body) ?? ValidateRecipientCount(draft.RecipientCount)
              ?? ValidateAttachments(draft.DistinctAttachmentFileIds);

    /// <summary>The distinct addresses that are not well formed, as given.</summary>
    public static IReadOnlyList<string> MalformedAddresses(PlayerMessageDraft draft) =>
        [.. draft.DistinctRecipientAddresses.Where(address => !InboxAddresses.TryParse(address, out _))];

    private static MessageOutcome? Validate(Guid messageId, string? title, string? body, int recipientCount) =>
        messageId == Guid.Empty ? MessageOutcome.InvalidMessageId
        : ValidateTexts(title, body) ?? ValidateRecipientCount(recipientCount);

    private static MessageOutcome? ValidateTexts(string? title, string? body) =>
        !MessageTexts.IsValidTitle(title) ? MessageOutcome.InvalidTitle
        : !MessageTexts.IsValidBody(body) ? MessageOutcome.InvalidBody
        : null;

    private static MessageOutcome? ValidateAttachments(IReadOnlyList<Guid> fileIds) =>
        fileIds.Count > MessageTexts.MaximumAttachments || fileIds.Contains(Guid.Empty)
            ? MessageOutcome.InvalidAttachments
            : null;

    private static MessageOutcome? ValidateRecipientCount(int recipientCount) =>
        recipientCount == 0 ? MessageOutcome.NoRecipients
        : recipientCount > MessageTexts.MaximumRecipients ? MessageOutcome.TooManyRecipients
        : null;
}
