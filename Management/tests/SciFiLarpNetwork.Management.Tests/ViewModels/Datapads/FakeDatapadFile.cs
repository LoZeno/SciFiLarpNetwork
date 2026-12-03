namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

internal sealed class FakeDatapadFile(Guid id, Guid? parentId, string title, DateTimeOffset createdAtUtc)
{
    public Guid Id { get; } = id;

    public Guid? ParentId { get; set; } = parentId;

    public string Title { get; set; } = title;

    public string Body { get; set; } = string.Empty;

    public int EncryptionLevel { get; set; }

    public DateTimeOffset CreatedAtUtc { get; } = createdAtUtc;

    public long Version { get; set; } = 1;
}
