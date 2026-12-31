namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A node the hacker opened in the breach.</summary>
/// <param name="LevelRaisedVersion">The node stays open while its own version of the last raise is still this one.</param>
/// <param name="Version">The version of the node the hacker got into; 0 when stored before WEBFORM-11.</param>
public sealed record OpenedBreachNode(Guid NodeId, long LevelRaisedVersion, long Version = 0);
