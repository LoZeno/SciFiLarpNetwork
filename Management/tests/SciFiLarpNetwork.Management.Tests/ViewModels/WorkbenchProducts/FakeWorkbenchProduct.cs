namespace SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts;

internal sealed class FakeWorkbenchProduct(string name, string pickupCode)
{
    public Guid Id { get; } = Guid.NewGuid();

    public string Name { get; } = name;

    public string PickupCode { get; } = pickupCode;

    public string State { get; set; } = "waiting";

    public string Workbench { get; init; } = "biochemistryLab";

    public string SubjectKind { get; init; } = "substance";

    public Guid? CopyId { get; set; }
}
