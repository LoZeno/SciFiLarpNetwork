namespace SciFiLarpNetwork.Management.Api.WorkbenchProducts;

/// <param name="Workbench">The workbench it was made at, such as <c>biochemistryLab</c>.</param>
/// <param name="SubjectKind">Which card it prints on: <c>item</c> or <c>substance</c>.</param>
/// <param name="State">One of the state constants of this type.</param>
/// <param name="CopyId">The copy its card stands for, once printed.</param>
public sealed record WorkbenchProductProperties(
    Guid ProductId,
    DateTimeOffset MadeAtUtc,
    string CharacterName,
    string Workbench,
    string SubjectKind,
    string ProductName,
    string PickupCode,
    string State,
    Guid? CopyId)
{
    public const string Waiting = "waiting";
    public const string Printed = "printed";
}
