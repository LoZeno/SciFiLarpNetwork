namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>One row of the hacking preview, ready to show.</summary>
public sealed record HackingPreviewRow(
    string Level,
    string Hits,
    string Cooldown,
    string Duration,
    string Keys,
    string ShortestTime,
    string SmallFolder,
    string LargeFolder);
