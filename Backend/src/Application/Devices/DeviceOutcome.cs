namespace SciFiLarpNetwork.Backend.Application.Devices;

public enum DeviceOutcome
{
    Succeeded,
    NotFound,
    StaleVersion,
    InvalidName,
    NameAlreadyUsed,
    NoNetworkSelected,
    DuplicateNetwork,
    NetworkUnavailable,
    CodeNetworksUnavailable,
    CodeUnknown,
    CodeUsed,
    CodeExpired
}
