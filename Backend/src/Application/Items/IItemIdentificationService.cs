namespace SciFiLarpNetwork.Backend.Application.Items;

/// <summary>Items as players identify them (WEBFORM-19).</summary>
public interface IItemIdentificationService
{
    /// <summary>
    /// Finds the item on a scanned card, with its current details. Deactivated cards and cards of archived items are
    /// identified too.
    /// </summary>
    /// <param name="code">The text the scanner read, which may be anything.</param>
    Task<ItemIdentificationResult> IdentifyAsync(string? code, CancellationToken cancellationToken = default);
}
