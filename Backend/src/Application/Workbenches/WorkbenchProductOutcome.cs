namespace SciFiLarpNetwork.Backend.Application.Workbenches;

public enum WorkbenchProductOutcome
{
    Succeeded,
    InvalidRequestId,
    RequestIdInUse,
    RequestCancelled,
    NotFound,

    /// <summary>The product was printed after the administrator looked at it.</summary>
    AlreadyPrinted,

    NotPrinted,
    AlreadyHandedOver,
    Cancelled,
    WrongPickupCode,
    ConcurrentChange
}
