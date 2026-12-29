namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="DatapadName">The datapad chosen for copies; <see langword="null"/> until one is.</param>
public sealed record BreachProperties(Guid NetworkId, string NetworkCode, string? DatapadName);
