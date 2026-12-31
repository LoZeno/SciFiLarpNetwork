namespace SciFiLarpNetwork.Management.Tests.ViewModels.News;

/// <summary>What a hacker did to a story of the fake API, and the text from before it.</summary>
internal sealed record FakeHack(string EarlierTitle, string EarlierBody, Guid HackerId, DateTimeOffset ChangedAt)
{
    public int HackerCount { get; init; } = 1;
}
