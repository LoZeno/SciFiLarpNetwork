namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>What a player's recipient names once resolved: a typed address, or an inbox found for it.</summary>
internal sealed record RecipientTarget(string? Address, Guid? InboxId)
{
    public static RecipientTarget Of(string address) => new(address, null);

    public static RecipientTarget Of(Guid inboxId) => new(null, inboxId);
}
