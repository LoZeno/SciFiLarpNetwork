using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.Breaches;

public static class BreachNodeKinds
{
    extension(BreachNodeKind kind)
    {
        /// <summary>What a node of this kind is as the target of a hacking challenge, and in the hacking log.</summary>
        public HackingTarget Target => kind == BreachNodeKind.Inbox ? HackingTarget.Inbox : HackingTarget.Storage;
    }
}
