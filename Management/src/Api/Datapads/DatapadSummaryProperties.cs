namespace SciFiLarpNetwork.Management.Api.Datapads;

/// <summary>A datapad as the list shows it.</summary>
internal sealed record DatapadSummaryProperties(Guid DatapadId, string Name, string AccessCode, int HackingDifficulty, bool IsArchived);
