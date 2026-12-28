namespace SciFiLarpNetwork.Management.ViewModels.HackingLog;

/// <summary>The datapad whose entries the hacking log is opened with.</summary>
/// <param name="Href">The address the datapad advertises for its entries.</param>
public sealed record HackingLogDatapad(Guid DatapadId, string Name, string Href);
