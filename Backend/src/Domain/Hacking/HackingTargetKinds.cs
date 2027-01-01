namespace SciFiLarpNetwork.Backend.Domain.Hacking;

public static class HackingTargetKinds
{
    extension(HackingTarget target)
    {
        /// <summary>Whether the target can only be reached inside a breached network (SPEC-68).</summary>
        public bool IsInsideBreach =>
            target is HackingTarget.Inbox or HackingTarget.Storage or HackingTarget.Message or HackingTarget.PersonalFolder
                or HackingTarget.PersonalFile or HackingTarget.NewsStory or HackingTarget.PlantedStory;
    }
}
