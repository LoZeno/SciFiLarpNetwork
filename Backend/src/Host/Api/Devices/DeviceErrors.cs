using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Devices;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>Maps device outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class DeviceErrors
{
    public const string DeviceNotRegistered = "errors.deviceNotRegistered";
    public const string DeviceNetworkNotAllowed = "errors.deviceNetworkNotAllowed";
    public const string DeviceAlreadyRegistered = "errors.deviceAlreadyRegistered";
    public const string DeviceRegistrationRemoved = "errors.deviceRegistrationRemoved";
    public const string InvalidDeviceName = "errors.invalidDeviceName";
    public const string DeviceNameAlreadyUsed = "errors.deviceNameAlreadyUsed";
    public const string NoNetworkSelected = "errors.noNetworkSelected";
    public const string DuplicateDeviceNetwork = "errors.duplicateDeviceNetwork";
    public const string NetworkUnavailable = "errors.networkUnavailable";
    public const string RegistrationCodeUnknown = "errors.registrationCodeUnknown";
    public const string RegistrationCodeUsed = "errors.registrationCodeUsed";
    public const string RegistrationCodeExpired = "errors.registrationCodeExpired";
    public const string RegistrationCodeNetworksUnavailable = "errors.registrationCodeNetworksUnavailable";
    public const string TooManyRegistrationAttempts = "errors.tooManyRegistrationAttempts";

    public static ApiException ToApiException(DeviceOutcome outcome) =>
        outcome switch
        {
            DeviceOutcome.NotFound => Create(StatusCodes.Status404NotFound, DeviceRegistrationRemoved),
            DeviceOutcome.StaleVersion => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            DeviceOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidDeviceName),
            DeviceOutcome.NameAlreadyUsed => Create(StatusCodes.Status409Conflict, DeviceNameAlreadyUsed),
            DeviceOutcome.NoNetworkSelected => Create(StatusCodes.Status400BadRequest, NoNetworkSelected),
            DeviceOutcome.DuplicateNetwork => Create(StatusCodes.Status400BadRequest, DuplicateDeviceNetwork),
            DeviceOutcome.NetworkUnavailable => Create(StatusCodes.Status409Conflict, NetworkUnavailable),
            DeviceOutcome.CodeUnknown => Create(StatusCodes.Status400BadRequest, RegistrationCodeUnknown),
            DeviceOutcome.CodeUsed => Create(StatusCodes.Status409Conflict, RegistrationCodeUsed),
            DeviceOutcome.CodeExpired => Create(StatusCodes.Status409Conflict, RegistrationCodeExpired),
            DeviceOutcome.CodeNetworksUnavailable => Create(StatusCodes.Status409Conflict, RegistrationCodeNetworksUnavailable),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static ApiException NotRegistered() => Create(StatusCodes.Status403Forbidden, DeviceNotRegistered);

    public static ApiException NetworkNotAllowed() => Create(StatusCodes.Status403Forbidden, DeviceNetworkNotAllowed);

    public static ApiException AlreadyRegistered() => Create(StatusCodes.Status409Conflict, DeviceAlreadyRegistered);

    public static ApiException RegistrationRemoved() => Create(StatusCodes.Status404NotFound, DeviceRegistrationRemoved);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
