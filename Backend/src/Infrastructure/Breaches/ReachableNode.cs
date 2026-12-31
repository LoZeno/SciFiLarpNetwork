using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A node that the hacker can see, with what only the server may know.</summary>
/// <param name="TargetName">The address with the character's name, for the hacking log.</param>
/// <param name="LevelRaisedVersion">The version of the inbox or the Storage that last raised its level; 0 for none.</param>
/// <param name="Version">The version of the inbox or the Storage that this was read from.</param>
internal sealed record ReachableNode(
    Guid NodeId,
    BreachNodeKind Kind,
    string Label,
    string TargetName,
    int Level,
    long LevelRaisedVersion,
    long Version)
{
    public bool IsOpenIn(BreachDocument? breach) =>
        breach is not null
        && breach.OpenedNodes.Any(opened => opened.NodeId == NodeId && opened.LevelRaisedVersion == LevelRaisedVersion);
}
