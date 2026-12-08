namespace SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;

/// <param name="NetworkName">The network and the inbox name together; unique, so a name is used once per network.</param>
public sealed record InboxDocument(
    Guid Id,
    Guid CharacterId,
    Guid NetworkId,
    string Name,
    string NetworkName,
    bool IsOpen)
{
    /// <summary>The inbox stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    public static string NetworkNameKey(Guid networkId, string name) => $"{networkId:N}/{name}";
}
