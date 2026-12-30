using SciFiLarpNetwork.Backend.Domain.Inboxes;

namespace SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;

/// <summary>How the hacking log names an inbox or a Storage. Only game masters may read it.</summary>
internal static class NodeTargetNames
{
    /// <param name="name">The inbox name, or the Storage's own identifier.</param>
    public static string Format(string name, string networkCode, string characterName) =>
        $"{InboxAddresses.Format(name, networkCode)} ({characterName})";
}
