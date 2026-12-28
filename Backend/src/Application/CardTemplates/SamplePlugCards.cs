using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.CardTemplates;

/// <summary>
/// Made-up cards that check and preview a plug-card template: a guarantee plug with limited uses, a boost plug with a very
/// long name and large numbers, a permanent plug, and a single-use one, so a template meets the cases real data can bring.
/// </summary>
public static class SamplePlugCards
{
    public static IReadOnlyList<PlugCard> Cards { get; } =
    [
        new("Skeleton key", PlugPower.Guarantee(3), PlugUsageMode.Limited, 5, "K7QM-3XRP-W9TD-H4VN"),
        new("Experimental quantum decryption spike of the Outer Nebula Relays", PlugPower.Boost(1234.75m, 123456),
            PlugUsageMode.Limited, 1000, "ZZ9Y-8WXV-7UTS-6RQP"),
        new("Maintenance dongle", PlugPower.Boost(0.5m, 4), PlugUsageMode.Permanent, null, "A2B3-C4D5-E6F7-G8H9"),
        new("Burner chip", PlugPower.Guarantee(8), PlugUsageMode.SingleUse, 1, "HJKM-NPQR-STUV-WXYZ")
    ];
}
