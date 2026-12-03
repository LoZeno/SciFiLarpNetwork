namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Everything a datapad card prints about one copy.</summary>
/// <param name="QrCode">The copy's QR code, or a sample code for a preview.</param>
/// <param name="IsArchived">Whether the datapad is archived; reprints of archived datapads are allowed.</param>
public sealed record DatapadCard(string Name, string AccessCode, string? Description, string QrCode, bool IsArchived);
