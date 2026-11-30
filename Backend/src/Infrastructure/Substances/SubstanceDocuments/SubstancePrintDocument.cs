namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

/// <param name="SubstanceIds">The printed substances, in print order.</param>
/// <param name="CopyIds">The copies made, substance by substance in print order.</param>
public sealed record SubstancePrintDocument(Guid Id, Guid[] SubstanceIds, int CopiesPerSubstance, Guid[] CopyIds)
{
    /// <summary>The print stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
