using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <summary>Maps the refusals of a product change to stable Siren error codes, which are also localization keys.</summary>
public static class WorkbenchProductErrors
{
    public const string ProductAlreadyPrinted = "errors.productAlreadyPrinted";
    public const string ProductNotPrinted = "errors.productNotPrinted";
    public const string ProductAlreadyHandedOver = "errors.productAlreadyHandedOver";
    public const string ProductCancelled = "errors.productCancelled";
    public const string WrongPickupCode = "errors.wrongPickupCode";
    public const string UnknownProducts = "errors.unknownProducts";

    /// <summary>The error detail listing the requested products that do not exist.</summary>
    public const string ProductIdsErrorKey = "productIds";

    public static ApiException ToApiException(WorkbenchProductOutcome outcome) =>
        outcome switch
        {
            WorkbenchProductOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            WorkbenchProductOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            WorkbenchProductOutcome.WrongPickupCode => Create(StatusCodes.Status400BadRequest, WrongPickupCode),
            WorkbenchProductOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            WorkbenchProductOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            WorkbenchProductOutcome.AlreadyPrinted => Create(StatusCodes.Status409Conflict, ProductAlreadyPrinted),
            WorkbenchProductOutcome.NotPrinted => Create(StatusCodes.Status409Conflict, ProductNotPrinted),
            WorkbenchProductOutcome.AlreadyHandedOver => Create(StatusCodes.Status409Conflict, ProductAlreadyHandedOver),
            WorkbenchProductOutcome.Cancelled => Create(StatusCodes.Status409Conflict, ProductCancelled),
            WorkbenchProductOutcome.ConcurrentChange =>
                Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
