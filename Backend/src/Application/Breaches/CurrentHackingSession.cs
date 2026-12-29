using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// The hacker on the requesting device, after every session rule passed: the session is not over, it belongs to this
/// device, the sign-in rules still let the character in, and the device check still opens its network.
/// </summary>
public sealed record CurrentHackingSession(DeviceSummary Device, HackingSession Session, NetworkSummary Network);
