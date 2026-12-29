using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api.WorkbenchProducts;

namespace SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

/// <summary>One product row: its localized texts, and the actions the API offers for it.</summary>
public sealed record WorkbenchProductListItem(
    SirenSubEntity Resource,
    WorkbenchProductProperties Product,
    string MadeAt,
    string Workbench,
    string Kind,
    string State)
{
    public string CharacterName => Product.CharacterName;

    public string ProductName => Product.ProductName;

    public string PickupCode => Product.PickupCode;

    /// <summary>The whole row in one line, for screen readers.</summary>
    public string DisplayName => $"{MadeAt}, {CharacterName}, {Workbench}, {Kind}, {ProductName}, {PickupCode}, {State}";
}
