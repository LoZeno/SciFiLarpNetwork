namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <param name="Title">The network name, marked when the network is the default or disabled.</param>
public sealed record NetworkChoice(Guid NetworkId, string Title, bool IsEnabled, bool IsDefault);
