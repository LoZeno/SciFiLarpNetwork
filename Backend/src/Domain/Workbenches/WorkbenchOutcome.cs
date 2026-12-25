namespace SciFiLarpNetwork.Backend.Domain.Workbenches;

/// <summary>How a completed attempt ended. Stored by name.</summary>
public enum WorkbenchOutcome
{
    /// <summary>A product was made and every card was used up.</summary>
    Made,

    /// <summary>The mix makes something above the character's level; nothing was used up.</summary>
    BeyondSkill,

    /// <summary>The mix makes nothing; nothing was used up.</summary>
    NothingMade,

    /// <summary>The mix makes nothing, and every card was used up because the workbench's failure switch was on.</summary>
    NothingMadeUsedUp,

    /// <summary>A card was used up elsewhere during the wait; no other card was used up.</summary>
    CardUsedUpElsewhere
}
