using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.HackingPlugs;

/// <summary>Decides whether a plug can be used for a challenge (SPEC-27).</summary>
public static class PlugUseRules
{
    public static bool AcceptsPlugs(HackingTarget target) =>
        target is HackingTarget.Datapad or HackingTarget.DatapadFolder or HackingTarget.DatapadFile
            or HackingTarget.Inbox or HackingTarget.Storage or HackingTarget.Message
            or HackingTarget.PersonalFolder or HackingTarget.PersonalFile;

    /// <param name="remainingUses"><see langword="null"/> for a permanent plug.</param>
    /// <param name="difficulty">The final difficulty of the challenge, with every bonus.</param>
    /// <returns><see langword="null"/> when the plug can be used.</returns>
    public static PlugUseRefusal? Refusal(PlugPower power, bool isArchived, int? remainingUses, int difficulty) =>
        isArchived ? PlugUseRefusal.PlugArchived
        : remainingUses <= 0 ? PlugUseRefusal.PlugExhausted
        : !power.AppliesTo(difficulty) ? PlugUseRefusal.PlugTooWeak
        : null;
}
