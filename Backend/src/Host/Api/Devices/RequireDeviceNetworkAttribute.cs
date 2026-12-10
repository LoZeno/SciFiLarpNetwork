using Microsoft.AspNetCore.Mvc;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// The device check for player-facing actions that open a network. The action's <c>networkId</c> route value must name
/// an enabled network on the list of the device the cookie belongs to; otherwise the request is refused before the
/// action runs. The action reads the opened network from the <see cref="Application.Devices.DeviceNetworkAccess"/>
/// request feature.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireDeviceNetworkAttribute() : TypeFilterAttribute(typeof(DeviceNetworkFilter));
