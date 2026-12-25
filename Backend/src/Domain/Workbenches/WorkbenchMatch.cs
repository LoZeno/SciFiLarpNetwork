namespace SciFiLarpNetwork.Backend.Domain.Workbenches;

/// <summary>What the mix matched when the attempt started. Stored by name.</summary>
public enum WorkbenchMatch
{
    /// <summary>No recipe of the workbench.</summary>
    Nothing,

    /// <summary>A recipe whose level is above the character's.</summary>
    BeyondSkill,

    /// <summary>A recipe the character can make.</summary>
    Product
}
