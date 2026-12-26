using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>A draft to ask an encryption for. It is checked as a send would be, and never kept.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MessageEncryptionRequest(
    IReadOnlyList<string>? Addresses,
    bool? ToReplySender,
    [Required(AllowEmptyStrings = true)] string Title,
    [Required(AllowEmptyStrings = true)] string Body,
    Guid? ReplyToMessageId,
    IReadOnlyList<PickedContactRequest>? Contacts = null,
    IReadOnlyList<Guid>? AttachmentFileIds = null)
{
    public PlayerMessageDraft ToDraft() =>
        new(Addresses ?? [], Title, Body, ReplyToMessageId, ToReplySender ?? false,
            [.. (Contacts ?? []).Select(contact => contact.ToContact())], AttachmentFileIds);
}
