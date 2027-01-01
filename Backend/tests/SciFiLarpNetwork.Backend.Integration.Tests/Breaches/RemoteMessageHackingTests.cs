using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Hacking the messages of an inbox through a bridge (SPEC-50).</summary>
[Collection("Breaches database")]
public sealed class RemoteMessageHackingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachMessageTestData _messages = new(factory);
    private RemoteHackingTestData _data = null!;
    private Guid _place;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _data = new RemoteHackingTestData(factory, _messages.Nodes.Breaches);
        await _messages.StartAsync(_data.BreachedAsync);
        _place = _messages.PlaceOf(await _messages.MessageInAsync(MailboxView.Inbox, level: 1));
        await _messages.OpenInboxAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task MessageIsHarderByTheBonus()
    {
        Assert.Equal(3, await _data.DifficultyAsync(_messages.Hacker, _place, "message"));
    }

    [Fact]
    public async Task WonMessageIsReadable()
    {
        await _messages.HackAsync(_place);

        Assert.True(await _messages.IsReadableAsync(_place));
    }
}
