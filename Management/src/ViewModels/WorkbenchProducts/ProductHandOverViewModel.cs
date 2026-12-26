using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

/// <summary>Asks for the pickup code the player shows. A refused hand-over keeps the dialog open with the reason.</summary>
public sealed class ProductHandOverViewModel : CatalogEditorViewModel
{
    private readonly Func<ProductHandOverViewModel, Task<bool>> _handOver;
    private string _pickupCodeText = string.Empty;

    internal ProductHandOverViewModel(
        IManagementLocalizer localizer,
        string locale,
        WorkbenchProductListItem product,
        Func<ProductHandOverViewModel, Task<bool>> handOver)
        : base(localizer, locale, "workbenchProducts.handOver")
    {
        _handOver = handOver;
        ProductText = $"{product.ProductName} ({product.CharacterName})";
    }

    /// <summary>The product and the character who made it.</summary>
    public string ProductText { get; }

    public string PickupCodeLabel => Translate("workbenchProducts.pickupCode");

    public string HandOverLabel => Translate("workbenchProducts.handOver");

    public string PickupCodeText
    {
        get => _pickupCodeText;
        set
        {
            if (_pickupCodeText == value)
            {
                return;
            }

            _pickupCodeText = value;
            OnPropertyChanged();
        }
    }

    private protected override Task<bool> SubmitAsync() => _handOver(this);
}
