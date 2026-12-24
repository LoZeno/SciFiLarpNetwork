namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

/// <summary>A printed card that a player can identify.</summary>
internal sealed record IdentifiableCard(Guid CopyId, string QrCode);
