using SciFiLarpNetwork.Backend.Domain.Contacts;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Contacts;

public sealed class ContactRulesTests
{
    private static readonly Guid InboxId = new("5b0c8f2e-0d52-4d0d-9c1c-1f5c8a6f7e21");

    [Theory]
    [InlineData(1, true)]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void NameHasAMaximumLength(int length, bool isValid) =>
        Assert.Equal(isValid, ContactRules.IsValidName(new string('a', length)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NameCannotBeEmpty(string? name) => Assert.False(ContactRules.IsValidName(name));

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void NotesHaveAMaximumLength(int length, bool isValid) =>
        Assert.Equal(isValid, ContactRules.IsValidNotes(new string('a', length)));

    [Fact]
    public void NotesAreOptional() => Assert.True(ContactRules.IsValidNotes(null));

    [Fact]
    public void NotesCannotHoldANullCharacter() => Assert.False(ContactRules.IsValidNotes("a\0b"));

    [Fact]
    public void AnInboxAlwaysHasTheSameList() => Assert.Equal(ContactRules.ListId(InboxId), ContactRules.ListId(InboxId));

    [Fact]
    public void TheListIsNotTheInboxItself() => Assert.NotEqual(InboxId, ContactRules.ListId(InboxId));

    [Fact]
    public void AnotherInboxHasAnotherList() => Assert.NotEqual(ContactRules.ListId(InboxId), ContactRules.ListId(Guid.NewGuid()));
}
