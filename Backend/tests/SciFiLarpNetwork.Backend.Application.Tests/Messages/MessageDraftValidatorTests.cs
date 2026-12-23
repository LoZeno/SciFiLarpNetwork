using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Tests.Application.Messages;

public sealed class MessageDraftValidatorTests
{
    private static readonly Guid Sender = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Recipient = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private static MessageDraft Valid => new(Guid.Parse("00000000-0000-0000-0000-0000000000aa"), Sender, [Recipient], "Supply run", "Meet at the dock.");

    private static PlayerMessageDraft ValidAddressed => new(["#vex-tarn@core"], "Supply run", "Meet at the dock.");

    public static TheoryData<MessageDraft, MessageOutcome> InvalidDrafts => new()
    {
        { Valid with { MessageId = Guid.Empty }, MessageOutcome.InvalidMessageId },
        { Valid with { Title = " " }, MessageOutcome.InvalidTitle },
        { Valid with { Title = new string('t', 129) }, MessageOutcome.InvalidTitle },
        { Valid with { Body = null }, MessageOutcome.InvalidBody },
        { Valid with { Body = new string('b', 10001) }, MessageOutcome.InvalidBody },
        { Valid with { RecipientInboxIds = [] }, MessageOutcome.NoRecipients },
        { Valid with { RecipientInboxIds = null! }, MessageOutcome.NoRecipients },
        { Valid with { RecipientInboxIds = Enumerable.Range(0, 201).Select(_ => Guid.NewGuid()).ToArray() }, MessageOutcome.TooManyRecipients },
        { Valid with { Title = null, RecipientInboxIds = [] }, MessageOutcome.InvalidTitle }
    };

    public static TheoryData<PlayerMessageDraft, MessageOutcome> InvalidAddressedDrafts => new()
    {
        { ValidAddressed with { ToReplySender = true }, MessageOutcome.UnknownReplySource },
        { ValidAddressed with { Title = " " }, MessageOutcome.InvalidTitle },
        { ValidAddressed with { Body = " " }, MessageOutcome.InvalidBody },
        { ValidAddressed with { RecipientAddresses = [] }, MessageOutcome.NoRecipients },
        { ValidAddressed with { RecipientAddresses = null! }, MessageOutcome.NoRecipients },
        { ValidAddressed with { RecipientAddresses = [..Enumerable.Range(0, 201).Select(index => $"#user{index}@core")] }, MessageOutcome.TooManyRecipients },
        {
            ValidAddressed with
            {
                RecipientAddresses = [.. Enumerable.Range(0, 200).Select(index => $"#user{index}@core")],
                ReplyToMessageId = Guid.Parse("00000000-0000-0000-0000-0000000000dd"),
                ToReplySender = true
            },
            MessageOutcome.TooManyRecipients
        }
    };

    public static TheoryData<DeliveryCheck, MessageOutcome> InvalidChecks => new()
    {
        { new DeliveryCheck(Sender, []), MessageOutcome.NoRecipients },
        { new DeliveryCheck(Sender, null!), MessageOutcome.NoRecipients },
        { new DeliveryCheck(Sender, [.. Enumerable.Range(0, 201).Select(_ => Guid.NewGuid())]), MessageOutcome.TooManyRecipients }
    };

    [Theory]
    [MemberData(nameof(InvalidChecks))]
    public void InvalidDeliveryCheckIsRejected(DeliveryCheck check, MessageOutcome expected) =>
        Assert.Equal(expected, MessageDraftValidator.Validate(check));

    [Fact]
    public void DeliveryCheckOfTwoHundredRepeatedInboxesIsValid() =>
        Assert.Null(MessageDraftValidator.Validate(new DeliveryCheck(Sender, [.. Enumerable.Repeat(Recipient, 201)])));

    [Theory]
    [MemberData(nameof(InvalidDrafts))]
    public void InvalidDraftIsRejectedWithItsFirstFailedCheck(MessageDraft draft, MessageOutcome expected) =>
        Assert.Equal(expected, MessageDraftValidator.Validate(draft));

    [Theory]
    [MemberData(nameof(InvalidAddressedDrafts))]
    public void InvalidAddressedDraftIsRejectedWithItsFirstFailedCheck(PlayerMessageDraft draft, MessageOutcome expected) =>
        Assert.Equal(expected, MessageDraftValidator.Validate(draft));

    [Fact]
    public void CompleteDraftIsValid() =>
        Assert.Null(MessageDraftValidator.Validate(Valid));

    [Fact]
    public void CompleteAddressedDraftIsValid() =>
        Assert.Null(MessageDraftValidator.Validate(ValidAddressed));

    [Fact]
    public void UneditedReplySenderAloneIsARecipient() =>
        Assert.Null(MessageDraftValidator.Validate(ValidAddressed with
        {
            RecipientAddresses = [],
            ReplyToMessageId = Guid.Parse("00000000-0000-0000-0000-0000000000dd"),
            ToReplySender = true
        }));

    [Fact]
    public void TwoHundredRecipientsAreValid() =>
        Assert.Null(MessageDraftValidator.Validate(Valid with { RecipientInboxIds = Enumerable.Range(0, 200).Select(_ => Guid.NewGuid()).ToArray() }));

    [Fact]
    public void TwoHundredAddressesAreValid() =>
        Assert.Null(MessageDraftValidator.Validate(
            ValidAddressed with { RecipientAddresses = [.. Enumerable.Range(0, 200).Select(index => $"#user{index}@core")] }));

    [Fact]
    public void RecipientsListedTwiceCountOnce() =>
        Assert.Null(MessageDraftValidator.Validate(Valid with { RecipientInboxIds = [.. Enumerable.Repeat(Recipient, 201)] }));

    [Fact]
    public void AddressesGivenTwiceInAnyCaseCountOnce() =>
        Assert.Null(MessageDraftValidator.Validate(ValidAddressed with
        {
            RecipientAddresses = [.. Enumerable.Range(0, 201).Select(index => index % 2 == 0 ? "#Vex@Core" : " #vex@core ")]
        }));

    [Fact]
    public void DistinctRecipientsKeepTheirFirstOrder() =>
        Assert.Equal([Recipient, Sender], (Valid with { RecipientInboxIds = [Recipient, Sender, Recipient] }).DistinctRecipientInboxIds);

    [Fact]
    public void DistinctAddressesKeepTheFirstSpellingTrimmed() =>
        Assert.Equal(["#Vex@Core", "#kira@rim"],
            (ValidAddressed with { RecipientAddresses = [" #Vex@Core ", "#kira@rim", "#vex@core"] }).DistinctRecipientAddresses);

    [Fact]
    public void MalformedAddressesAreListedAsGiven() =>
        Assert.Equal(["vex@core", "#vex tarn@core"],
            MessageDraftValidator.MalformedAddresses(ValidAddressed with { RecipientAddresses = ["vex@core", "#kira@rim", "#vex tarn@core"] }));

    [Fact]
    public void MissingAddressIsListedAsMalformed() =>
        Assert.Equal([""], MessageDraftValidator.MalformedAddresses(ValidAddressed with { RecipientAddresses = [null!, "#kira@rim"] }));
}
