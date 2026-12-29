namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

/// <summary>A deleted folder or file; a folder has no body.</summary>
internal sealed class FakeDeletedDatapadItem(Guid id, Guid? parentId, string name, DateTimeOffset createdAtUtc, bool isFolder)
{
    public Guid Id { get; } = id;

    public Guid? ParentId { get; } = parentId;

    public string Name { get; } = name;

    public DateTimeOffset CreatedAtUtc { get; } = createdAtUtc;

    public bool IsFolder { get; } = isFolder;

    public string Body { get; init; } = string.Empty;

    public int EncryptionLevel { get; init; }

    public int DeletedEffectiveLevel { get; set; }

    public int RestoredEffectiveLevel { get; set; }

    public string? DeletedByCharacter { get; init; }

    public string? DeletedByAdministrator { get; init; }

    public DateTimeOffset DeletedAtUtc { get; } = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);

    public long Version { get; set; } = 3;
}
