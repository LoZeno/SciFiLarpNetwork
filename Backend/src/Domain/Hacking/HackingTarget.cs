namespace SciFiLarpNetwork.Backend.Domain.Hacking;

/// <summary>What a simulated hacking challenge is played against. Plugs work on some of these only (SPEC-27).</summary>
public enum HackingTarget
{
    Datapad,
    DatapadFolder,
    DatapadFile,
    Inbox,
    Storage,
    Message,
    PersonalFolder,
    PersonalFile,
    Network,
    NewsStory,
    PlantedStory,
    TrackedHacker
}
