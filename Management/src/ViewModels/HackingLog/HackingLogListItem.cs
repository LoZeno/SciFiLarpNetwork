namespace SciFiLarpNetwork.Management.ViewModels.HackingLog;

/// <param name="Place">The network and device, empty when the entry has neither.</param>
/// <param name="Levels">The difficulty and the character's level, empty when the entry has neither.</param>
public sealed record HackingLogListItem(
    Guid EntryId,
    string Time,
    string Kind,
    string WhoActed,
    string Target,
    string Place,
    string Levels)
{
    public bool HasPlace => Place.Length > 0;

    public bool HasLevels => Levels.Length > 0;

    /// <summary>The whole entry in one text, for screen readers.</summary>
    public string DisplayName =>
        string.Join(" · ", new[] { Time, Kind, WhoActed, Target, Place, Levels }.Where(text => text.Length > 0));
}
