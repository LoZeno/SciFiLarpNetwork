namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>A datapad as the list shows it.</summary>
public sealed record DatapadSummary(Guid DatapadId, string Name, string AccessCode, int HackingDifficulty, bool IsArchived);
