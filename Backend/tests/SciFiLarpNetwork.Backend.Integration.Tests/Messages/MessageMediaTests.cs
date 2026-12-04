using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Messages;

[Collection("Backend database integration")]
public sealed class MessageMediaTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly MessageTestData _data = new(factory);

    private IMessageService Messages => _data.Messages;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SentMessageListsTheMediaItsBodyPlacesOnceInOrder()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        var video = await _data.UploadVideoAsync();
        var body = $"{NewsTestData.Embed(video)}\n\n{NewsTestData.Embed(picture)}\n\n{NewsTestData.Embed(video, "loop")}";

        var sent = await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Body = body });

        Assert.Equal([video.MediaId, picture.MediaId], sent.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task OpenedMessageListsItsMedia()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        var sent = await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) });

        var opened = await Messages.OpenMessageAsync(sent.MessageId, Token);

        Assert.Equal([picture.MediaId], opened.Value!.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task ReplyListsTheMediaItsBodyPlaces()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        var source = await _data.SendAsync(MessageTestData.Draft(kira, kira));

        var reply = await _data.SendAsync(MessageTestData.Draft(kira, kira) with
        {
            Body = $"See the map.\n\n{NewsTestData.Embed(picture)}",
            ReplyToMessageId = source.MessageId
        });

        Assert.Equal([picture.MediaId], reply.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task BodyThatBreaksTheSharedRulesIsRefusedAndNothingIsSent()
    {
        var kira = await _data.CreateCharacterAsync();
        var draft = MessageTestData.Draft(kira, kira) with { Body = "![Map](http://example.invalid/map.png)" };

        var result = await Messages.SendMessageAsync(draft, Token);

        Assert.Equal(
            new { Outcome = MessageOutcome.ExternalImage, Opened = MessageOutcome.NotFound },
            new { result.Outcome, Opened = (await Messages.OpenMessageAsync(draft.MessageId, Token)).Outcome });
    }

    private const string AnyMedia = "media:0f8fad5b-d9cb-469f-a165-70867728950e";

    public static TheoryData<string, MessageOutcome> BodiesBreakingTheSharedRules => new()
    {
        { $"![]({AnyMedia})", MessageOutcome.MissingMediaText },
        { "![Map](media:not-an-identifier)", MessageOutcome.InvalidMediaReference },
        {
            string.Join("\n\n", Enumerable.Range(0, 11).Select(index => $"![Picture {index}](media:{Guid.NewGuid():D})")),
            MessageOutcome.TooManyMedia
        }
    };

    [Theory]
    [MemberData(nameof(BodiesBreakingTheSharedRules))]
    public async Task BodyThatBreaksTheSharedRulesAnswersItsOwnOutcome(string body, MessageOutcome expected)
    {
        var kira = await _data.CreateCharacterAsync();

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(kira, kira) with { Body = body }, Token);

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task MessageCannotUseRemovedMedia()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        await _data.Media.RemoveMediaAsync(picture.MediaId, Token);

        var result = await Messages.SendMessageAsync(
            MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) }, Token);

        Assert.Equal(MessageOutcome.UnknownMedia, result.Outcome);
    }

    [Fact]
    public async Task VideoOptionsOnAPictureAreRefused()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();

        var result = await Messages.SendMessageAsync(
            MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture, "loop") }, Token);

        Assert.Equal(MessageOutcome.OptionsOnPicture, result.Outcome);
    }

    [Fact]
    public async Task MediaAMessageUsesCannotBeRemoved()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) });

        Assert.Equal(MediaOutcome.InUse, await _data.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task MediaUploadedFromMessagesIsStoredInTheMessagesFolder()
    {
        var picture = await _data.UploadPictureAsync();

        Assert.True(File.Exists(Path.Combine(factory.MediaRootPath, "Messages", picture.MediaId.ToString("D"))));
    }

    [Fact]
    public async Task ConcurrentRemovalAndSendNeverLeaveAMessageShowingRemovedMedia()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        var draft = MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) };

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var send = Messages.SendMessageAsync(draft, Token);
        var remove = _data.Media.RemoveMediaAsync(picture.MediaId, Token);
        await Task.WhenAll(send, remove);

        Assert.Contains(
            ((await send).Outcome, await remove),
            new[] { (MessageOutcome.Succeeded, MediaOutcome.ConcurrentChange), (MessageOutcome.UnknownMedia, MediaOutcome.Succeeded) });
    }

    [Fact]
    public async Task SimultaneousMessagesPlacingTheSameMediaAreBothSent()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        var firstDraft = MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) };
        var secondDraft = MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) };

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var first = Messages.SendMessageAsync(firstDraft, Token);
        var second = Messages.SendMessageAsync(secondDraft, Token);
        await Task.WhenAll(first, second);

        Assert.Equal(
            [(MessageOutcome.Succeeded, firstDraft.MessageId), (MessageOutcome.Succeeded, secondDraft.MessageId)],
            new[] { await first, await second }.Select(result => (result.Outcome, result.Value?.MessageId ?? Guid.Empty)));
    }

    [Fact]
    public async Task SimultaneousCopiesOfASubmissionWithMediaBothAnswerTheSameMessage()
    {
        var kira = await _data.CreateCharacterAsync();
        var picture = await _data.UploadPictureAsync();
        var draft = MessageTestData.Draft(kira, kira) with { Body = NewsTestData.Embed(picture) };

        factory.Clock.FirstReadBarrier = new Barrier(2);
        var first = Messages.SendMessageAsync(draft, Token);
        var second = Messages.SendMessageAsync(draft, Token);
        await Task.WhenAll(first, second);

        Assert.Equal(
            [(MessageOutcome.Succeeded, draft.MessageId), (MessageOutcome.Succeeded, draft.MessageId)],
            new[] { await first, await second }.Select(result => (result.Outcome, result.Value?.MessageId ?? Guid.Empty)));
    }
}
