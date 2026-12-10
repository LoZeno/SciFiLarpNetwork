using SciFiLarpNetwork.Backend.Application.Administration;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Maps administrator account command outcomes to stable Siren error codes. Each code is also its localization key.
/// </summary>
public static class AdministratorErrors
{
    public const string InvalidUserName = "errors.invalidUserName";
    public const string InvalidPassword = "errors.invalidPassword";
    public const string InvalidRole = "errors.invalidRole";
    public const string NameAlreadyUsed = "errors.nameAlreadyUsed";
    public const string LastAdministrator = "errors.lastAdministrator";
    public const string ConcurrentChange = "errors.concurrentChange";
    public const string TooManySignInAttempts = "errors.tooManySignInAttempts";

    public static ApiException ToApiException(AdministratorOperationResult result) =>
        result switch
        {
            AdministratorOperationResult.InvalidUserName => Create(StatusCodes.Status400BadRequest, InvalidUserName),
            AdministratorOperationResult.InvalidPassword => Create(StatusCodes.Status400BadRequest, InvalidPassword),
            AdministratorOperationResult.InvalidRole => Create(StatusCodes.Status400BadRequest, InvalidRole),
            AdministratorOperationResult.InvalidGrant => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            AdministratorOperationResult.AccountNameAlreadyUsed => Create(StatusCodes.Status409Conflict, NameAlreadyUsed),
            AdministratorOperationResult.LastAdministrator => Create(StatusCodes.Status409Conflict, LastAdministrator),
            AdministratorOperationResult.ConcurrentChange => Create(StatusCodes.Status409Conflict, ConcurrentChange),
            AdministratorOperationResult.AlreadyInitialized => Create(StatusCodes.Status409Conflict, ApiErrorCodes.Conflict),
            AdministratorOperationResult.AccountNotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            AdministratorOperationResult.ActorNoLongerAuthorized => Create(StatusCodes.Status403Forbidden, ApiErrorCodes.Forbidden),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
