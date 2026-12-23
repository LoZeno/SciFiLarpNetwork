namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>One recipient as a player's client named it, before it is resolved to an inbox.</summary>
/// <param name="Address">A well-formed typed address, trimmed.</param>
/// <param name="IsReplySender">The sender of the answered message, whose inbox comes from that message.</param>
internal sealed record PlayerRecipient(string? Address, bool IsReplySender)
{
    public static PlayerRecipient ReplySender { get; } = new(null, IsReplySender: true);

    public static PlayerRecipient Typed(string address) => new(address, IsReplySender: false);
}
