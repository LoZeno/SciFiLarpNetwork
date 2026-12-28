namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

internal sealed class FakeDatapad(Guid id, string name)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public string? Description { get; set; }

    public string AccessCode { get; set; } = "CODE1234";

    public int HackingDifficulty { get; set; }

    public bool IsReadWrite { get; set; }

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;

    public List<FakeDatapadFolder> Folders { get; } = [];

    public List<FakeDatapadFile> Files { get; } = [];

    public List<FakeDeletedDatapadItem> Deleted { get; } = [];
}
