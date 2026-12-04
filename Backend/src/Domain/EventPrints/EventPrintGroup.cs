namespace SciFiLarpNetwork.Backend.Domain.EventPrints;

/// <summary>The groups of an event's print list; each prints on its own card, into its own files.</summary>
public enum EventPrintGroup
{
    Items,

    /// <summary>Substances with the ingredient role, on the ingredient card.</summary>
    Ingredients,

    /// <summary>Medicines, toxins and drugs, on the substance card.</summary>
    Substances,

    Datapads
}
