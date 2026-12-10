namespace SciFiLarpNetwork.Management.Api.Devices;

/// <summary>An enabled network an administrator can choose for a device or a registration code.</summary>
internal sealed record DeviceNetworkChoiceProperties(Guid NetworkId, string Code, string Name, string Theme, bool IsDefault);
