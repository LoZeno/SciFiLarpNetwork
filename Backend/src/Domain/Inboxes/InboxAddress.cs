namespace SciFiLarpNetwork.Backend.Domain.Inboxes;

/// <summary>An inbox as players write it: <c>#&lt;inbox name&gt;@&lt;network code&gt;</c>.</summary>
/// <param name="Name">The normalized inbox name.</param>
/// <param name="NetworkCode">The normalized network code.</param>
public sealed record InboxAddress(string Name, string NetworkCode)
{
    public override string ToString() => InboxAddresses.Format(Name, NetworkCode);
}
