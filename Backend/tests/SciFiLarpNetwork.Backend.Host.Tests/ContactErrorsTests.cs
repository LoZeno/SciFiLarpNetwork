using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class ContactErrorsTests
{
    [Theory]
    [InlineData(ContactOutcome.NoInbox, 409, "errors.noSenderInbox")]
    [InlineData(ContactOutcome.NotFound, 404, "errors.notFound")]
    [InlineData(ContactOutcome.InvalidRequestId, 400, "errors.validation")]
    [InlineData(ContactOutcome.InvalidName, 400, "errors.invalidName")]
    [InlineData(ContactOutcome.InvalidAddress, 400, "errors.invalidContactAddress")]
    [InlineData(ContactOutcome.InvalidNotes, 400, "errors.invalidNotes")]
    [InlineData(ContactOutcome.MediaNotAllowed, 400, "errors.playerMediaNotAllowed")]
    [InlineData(ContactOutcome.AddressAlreadyUsed, 409, "errors.contactAlreadyExists")]
    [InlineData(ContactOutcome.TooManyContacts, 409, "errors.tooManyContacts")]
    [InlineData(ContactOutcome.ChangedSinceRead, 409, "errors.changedOnAnotherDevice")]
    [InlineData(ContactOutcome.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(ContactOutcome.RequestCancelled, 409, "errors.requestCancelled")]
    [InlineData(ContactOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(ContactOutcome outcome, int statusCode, string code)
    {
        var exception = ContactErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContactErrors.ToApiException(ContactOutcome.Succeeded));
}
