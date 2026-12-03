namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

internal sealed class FakeDatapadFolder(Guid id, Guid? parentId, string name, DateTimeOffset createdAtUtc)
{
    public Guid Id { get; } = id;

    public Guid? ParentId { get; set; } = parentId;

    public string Name { get; set; } = name;

    public int EncryptionLevel { get; set; }

    public DateTimeOffset CreatedAtUtc { get; } = createdAtUtc;

    public long Version { get; set; } = 1;
}
