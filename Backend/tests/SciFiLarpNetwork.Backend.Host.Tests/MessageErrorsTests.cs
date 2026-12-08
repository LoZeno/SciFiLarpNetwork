using SciFiLarpNetwork.Backend.Api.Messages;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class MessageErrorsTests
{
    private const string Subject = "00000000-0000-0000-0000-000000000007";

    [Theory]
    [InlineData(MessageOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(MessageOutcome.InvalidMessageId, 400, "errors.invalidMessageId")]
    [InlineData(MessageOutcome.InvalidTitle, 400, "errors.invalidMessageTitle")]
    [InlineData(MessageOutcome.InvalidBody, 400, "errors.invalidMessageBody")]
    [InlineData(MessageOutcome.NoRecipients, 400, "errors.noRecipients")]
    [InlineData(MessageOutcome.TooManyRecipients, 400, "errors.tooManyRecipients")]
    [InlineData(MessageOutcome.UnknownInboxes, 400, "errors.unknownInboxes")]
    [InlineData(MessageOutcome.ClosedSenderInbox, 409, "errors.closedSenderInbox")]
    [InlineData(MessageOutcome.NoSenderInbox, 409, "errors.noSenderInbox")]
    [InlineData(MessageOutcome.ArchivedCharacters, 409, "errors.archivedCharacters")]
    [InlineData(MessageOutcome.InvalidAddresses, 400, "errors.invalidAddresses")]
    [InlineData(MessageOutcome.UnknownReplySource, 400, "errors.unknownReplySource")]
    [InlineData(MessageOutcome.ExternalImage, 400, "errors.externalImage")]
    [InlineData(MessageOutcome.MissingMediaText, 400, "errors.missingMediaText")]
    [InlineData(MessageOutcome.InvalidMediaReference, 400, "errors.invalidMediaReference")]
    [InlineData(MessageOutcome.TooManyMedia, 400, "errors.tooManyMedia")]
    [InlineData(MessageOutcome.UnknownMedia, 400, "errors.unknownMedia")]
    [InlineData(MessageOutcome.OptionsOnPicture, 400, "errors.optionsOnPicture")]
    [InlineData(MessageOutcome.MessageIdInUse, 409, "errors.messageIdInUse")]
    public void OutcomeHasItsStableCode(MessageOutcome outcome, int statusCode, string code)
    {
        var exception = MessageErrors.ToApiException(new MessageResult<string>(outcome, null, []));

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Theory]
    [InlineData(MessageOutcome.UnknownInboxes, "inboxIds")]
    [InlineData(MessageOutcome.ArchivedCharacters, "characterIds")]
    [InlineData(MessageOutcome.InvalidAddresses, "addresses")]
    public void OutcomeListsWhatItIsAbout(MessageOutcome outcome, string key)
    {
        var exception = MessageErrors.ToApiException(new MessageResult<string>(outcome, null, [Subject]));

        Assert.Equal([Subject], exception.Errors![key]);
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MessageErrors.ToApiException(new MessageResult<string>(MessageOutcome.Succeeded, "sent", [])));

    [Fact]
    public void UnwrapReturnsTheValueOfASuccess() =>
        Assert.Equal("sent", MessageErrors.Unwrap(new MessageResult<string>(MessageOutcome.Succeeded, "sent", [])));
}
