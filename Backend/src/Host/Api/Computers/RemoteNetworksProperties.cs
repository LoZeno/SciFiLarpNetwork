namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="OpenNetworkId">The network the hacker is in at the moment, which may have no bridge any more; <see
/// langword="null"/> when they are in none.</param>
public sealed record RemoteNetworksProperties(Guid? OpenNetworkId, string? OpenNetworkName);
