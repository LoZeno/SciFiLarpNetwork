namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>A character's own products from every workbench, which it reads without any workbench access (WEBFORM-23).</summary>
public interface ICharacterProductService
{
    /// <param name="includeAll">Lists every product instead of only those still to collect.</param>
    Task<CharacterProductPage> GetProductsAsync(Guid characterId, bool includeAll, int pageNumber,
        CancellationToken cancellationToken = default);

    /// <summary>Whether a product of the character is still to collect.</summary>
    Task<bool> HasProductToCollectAsync(Guid characterId, CancellationToken cancellationToken = default);
}
