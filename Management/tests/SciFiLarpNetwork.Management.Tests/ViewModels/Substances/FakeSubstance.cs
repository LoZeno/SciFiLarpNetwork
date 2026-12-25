namespace SciFiLarpNetwork.Management.Tests.ViewModels.Substances;

internal sealed class FakeSubstance(Guid id, string name, Guid substanceTypeId, Guid rarityId)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public Guid SubstanceTypeId { get; set; } = substanceTypeId;

    public Guid RarityId { get; set; } = rarityId;

    public string? Description { get; set; }

    public string? Effect { get; set; }

    public int Cost { get; set; }

    public int RecipeLevel { get; set; }

    public DateOnly? ExpiresOn { get; set; }

    public string UseMode { get; set; } = "contact";

    public int Efficacy { get; set; } = 2;

    public Guid? ImageId { get; set; }

    public List<(Guid SubstanceId, int Quantity)> Ingredients { get; } = [];

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;
}

internal sealed class FakeSubstanceType(Guid id, string name, string role)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public string Role { get; } = role;

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;
}

internal sealed class FakeSubstanceCopy(Guid id, Guid substanceId, Guid printId)
{
    public Guid Id { get; } = id;

    public Guid SubstanceId { get; } = substanceId;

    public Guid PrintId { get; } = printId;

    public bool IsActive { get; set; }
}
