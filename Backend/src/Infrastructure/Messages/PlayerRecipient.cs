using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>One recipient as a player's client named it, before it is resolved to an inbox.</summary>
/// <param name="Address">A well-formed typed address, trimmed.</param>
/// <param name="IsReplySender">The sender of the answered message, whose inbox comes from that message.</param>
/// <param name="Contact">A picked contact, whose inbox comes from the sender's contacts.</param>
internal sealed record PlayerRecipient(string? Address, bool IsReplySender, PickedContact? Contact = null)
{
    public static PlayerRecipient ReplySender { get; } = new(null, IsReplySender: true);

    public static PlayerRecipient Typed(string address) => new(address, IsReplySender: false);

    public static PlayerRecipient Picked(PickedContact contact) => new(null, IsReplySender: false, contact);
}
