namespace SciFiLarpNetwork.Backend.Application.Copies;

/// <summary>One subject of a print and how many copies of it to print.</summary>
public sealed record PrintLine(Guid SubjectId, int Copies);
