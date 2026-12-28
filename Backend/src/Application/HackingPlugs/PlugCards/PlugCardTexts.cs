using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

/// <summary>The localized texts of the hacking plug cards.</summary>
/// <param name="Language">The two-letter language code of the texts.</param>
/// <param name="Labels">Localized labels, keyed by the names documented for plug-card templates.</param>
/// <param name="GuaranteeStrength">The strength of a guarantee plug, with <c>{0}</c> for its level.</param>
/// <param name="BoostStrength">
/// The strength of a boost plug, with <c>{0}</c> for the levels it adds and <c>{1}</c> for its ceiling difficulty.
/// </param>
public sealed record PlugCardTexts(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyDictionary<PlugKind, string> Kinds,
    IReadOnlyDictionary<PlugUsageMode, string> UsageModes,
    string GuaranteeStrength,
    string BoostStrength);
