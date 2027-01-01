using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Hacking;

public sealed class HackingTargetKindsTests
{
    /// <summary>Names every kind, so that a new one fails here until somebody decides where it is played.</summary>
    [Fact]
    public void EveryTargetIsInsideABreachOrOutside() =>
        Assert.Equal(
            new Dictionary<HackingTarget, bool>
            {
                [HackingTarget.Datapad] = false,
                [HackingTarget.DatapadFolder] = false,
                [HackingTarget.DatapadFile] = false,
                [HackingTarget.Inbox] = true,
                [HackingTarget.Storage] = true,
                [HackingTarget.Message] = true,
                [HackingTarget.PersonalFolder] = true,
                [HackingTarget.PersonalFile] = true,
                [HackingTarget.Network] = false,
                [HackingTarget.NewsStory] = true,
                [HackingTarget.PlantedStory] = true,
                [HackingTarget.TrackedHacker] = false
            },
            Enum.GetValues<HackingTarget>().ToDictionary(target => target, target => target.IsInsideBreach));
}
