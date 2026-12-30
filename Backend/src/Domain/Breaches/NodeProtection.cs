namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>
/// The protection level of an inbox or a Storage, each its own node of a breached network (SPEC-69): a whole number of 0 or
/// more, 0 at first. At 0 a hacker inside the network opens it without a challenge.
/// </summary>
public static class NodeProtection
{
    public static bool IsValidLevel(int level) => level >= 0;
}
