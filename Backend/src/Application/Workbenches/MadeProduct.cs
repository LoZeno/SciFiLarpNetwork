using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>What was made, as players may know it: either a substance or an item.</summary>
public sealed record MadeProduct
{
    private MadeProduct(string pickupCode, IdentifiedSubstance? substance, IdentifiedItem? item)
    {
        PickupCode = pickupCode;
        Substance = substance;
        Item = item;
    }

    public string PickupCode { get; }

    /// <summary><see langword="null"/> when an item was made.</summary>
    public IdentifiedSubstance? Substance { get; }

    /// <summary><see langword="null"/> when a substance was made.</summary>
    public IdentifiedItem? Item { get; }

    public static MadeProduct Of(string pickupCode, IdentifiedSubstance substance) => new(pickupCode, substance, null);

    public static MadeProduct Of(string pickupCode, IdentifiedItem item) => new(pickupCode, null, item);
}
