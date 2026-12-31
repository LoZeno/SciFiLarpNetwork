using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Breaches;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Integration.BreachAlerts;

/// <summary>What a finding tells about a message or a story, and what it keeps to itself (SPEC-70).</summary>
[Collection("BreachAlerts database")]
public sealed class BreachMessageAndNewsFindingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachMessageTestData _messages = new(factory);
    private readonly BreachNewsTestData _news = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OpenedInboxGoesByItsAddress()
    {
        await _messages.StartAsync();
        await _messages.OpenInboxAsync();

        Assert.Equal("#raven@enemy", (await FindingAsync(_messages)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task MessageGoesByItsInboxAndItsOtherSide()
    {
        await ReadMessageAsync();
        var finding = await FindingAsync(_messages);

        Assert.Equal(("#raven@enemy", true),
            (finding.GetProperty("nodeLabel").GetString(),
                finding.GetProperty("name").GetString()!.StartsWith("← #kael@enemy · ", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(BreachMessageTestData.Title)]
    [InlineData(BreachMessageTestData.Body)]
    [InlineData("Kael Two")]
    [InlineData("Mira Sol")]
    [InlineData("Dock map")]
    public async Task FindingOfAMessageKeepsItsContentAndNamesSecret(string secret)
    {
        await CopyAttachmentAsync();

        Assert.DoesNotContain(secret, (await FindingAsync(_messages)).GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CopiedAttachmentIsAnActionOnItsMessage()
    {
        await CopyAttachmentAsync();
        var finding = await FindingAsync(_messages);

        Assert.Equal(("message", "opened,attachmentCopied"), (finding.GetProperty("target").GetString(), ActionsOf(finding)));
    }

    [Fact]
    public async Task ChangedStoryGoesByItsHeadlineAlone()
    {
        await _news.StartAsync();
        await _news.ChangedAsync(await _news.UnlockedStoryAsync());
        var finding = await FindingAsync(new BreachAlertTestData(factory, _news.Breaches), _news);

        Assert.Equal(("newsStory", BreachNewsTestData.HackedTitle, "changed", false),
            (finding.GetProperty("target").GetString(), finding.GetProperty("name").GetString(), ActionsOf(finding),
                finding.GetRawText().Contains(BreachNewsTestData.HackedBody, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task PlantedStoryGoesByItsHeadlineAlone()
    {
        var planting = new PlantingTestData(factory);
        await planting.StartAsync();
        await planting.PlantedAsync();
        var data = new BreachAlertTestData(factory, planting.Breaches);
        data.Follow(planting.Network, planting.Hacker);
        var finding = await FirstFindingAsync(data);

        Assert.Equal(("newsStory", PlantingTestData.Title, "planted", false),
            (finding.GetProperty("target").GetString(), finding.GetProperty("name").GetString(), ActionsOf(finding),
                finding.GetRawText().Contains("Kira", StringComparison.Ordinal)));
    }

    private static string ActionsOf(JsonElement finding) =>
        string.Join(',', finding.GetProperty("actions").EnumerateArray().Select(done => done.GetProperty("action").GetString()));

    private async Task<Guid> ReadMessageAsync()
    {
        await _messages.StartAsync();
        var message = await _messages.MessageInAsync(MailboxView.Inbox, attachments: BreachMessageTestData.Attachment());
        await _messages.OpenInboxAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await _messages.OpenedAsync(_messages.PlaceOf(message));
        return message;
    }

    private async Task CopyAttachmentAsync()
    {
        await _messages.StartAsync();
        var attachment = BreachMessageTestData.Attachment();
        var message = await _messages.MessageInAsync(MailboxView.Inbox, attachments: attachment);
        await _messages.OpenInboxAsync();
        await _messages.OpenedAsync(_messages.PlaceOf(message));
        await new DatapadReaderTestData(factory).ReadWriteAsync();
        await _messages.ChooseDatapadAsync(DatapadReaderTestData.Code);
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        using var response = await _messages.SendCopyAsync(_messages.PlaceOf(message), attachment.AttachmentId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private Task<JsonElement> FindingAsync(BreachMessageTestData messages)
    {
        var data = new BreachAlertTestData(factory, messages.Nodes.Breaches);
        data.Follow(messages.Network, messages.Hacker);
        return FirstFindingAsync(data);
    }

    private static Task<JsonElement> FindingAsync(BreachAlertTestData data, BreachNewsTestData news)
    {
        data.Follow(news.Network, news.Hacker);
        return FirstFindingAsync(data);
    }

    private static async Task<JsonElement> FirstFindingAsync(BreachAlertTestData data)
    {
        var defender = await data.SignedInDefenderAsync();
        var alert = await data.RaisedForAsync(defender);
        await data.TrackAsync(defender, alert.Id);
        return Assert.Single(await data.FindingsAsync(defender));
    }
}
