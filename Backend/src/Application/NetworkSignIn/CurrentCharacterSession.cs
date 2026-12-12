using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;

namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>
/// The character signed in on the requesting device, after every session rule passed: the session is not expired, it
/// belongs to this device, the sign-in rules still let the character in, its access card is still the current
/// printing, and the device check still opens its network.
/// </summary>
public sealed record CurrentCharacterSession(DeviceSummary Device, CharacterSession Session, NetworkSummary Network);
