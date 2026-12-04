namespace SciFiLarpNetwork.Management.Api.EventPrints;

/// <param name="Group">The group: <c>items</c>, <c>ingredients</c>, <c>substances</c> or <c>datapads</c>.</param>
/// <param name="Entries">Every entry, archived ones included, in name order.</param>
/// <param name="CardCount">The cards a print makes, archived entries left out.</param>
/// <param name="PartCount">The files a print makes; 0 when there is nothing to print.</param>
/// <param name="Fingerprint">Identifies the cards the group prints; sent back with each part.</param>
internal sealed record EventPrintGroupProperties(
    string Group,
    IReadOnlyList<EventPrintEntryProperties> Entries,
    int CardCount,
    int PartCount,
    string Fingerprint);
