namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

internal sealed class FakeDatapadCopy(Guid id, Guid datapadId, Guid printId)
{
    public Guid Id { get; } = id;

    public Guid DatapadId { get; } = datapadId;

    public Guid PrintId { get; } = printId;

    public bool IsActive { get; set; } = true;
}
