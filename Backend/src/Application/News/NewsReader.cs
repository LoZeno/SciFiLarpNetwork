namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>The signed-in character reading the news of the signed-in network.</summary>
public sealed record NewsReader(Guid CharacterId, Guid NetworkId);
