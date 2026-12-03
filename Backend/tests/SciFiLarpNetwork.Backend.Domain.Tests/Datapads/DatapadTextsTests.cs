using SciFiLarpNetwork.Backend.Domain.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Datapads;

public sealed class DatapadTextsTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(7, true)]
    [InlineData(-1, false)]
    public void HackingDifficultyIsZeroOrMore(int difficulty, bool isValid)
    {
        Assert.Equal(isValid, DatapadTexts.IsValidHackingDifficulty(difficulty));
    }

    [Fact]
    public void MarkdownBodyIsValid()
    {
        Assert.True(DatapadTexts.IsValidBody("# Log\n\nThe *reactor* is offline."));
    }

    [Fact]
    public void BodyOfTheMaximumLengthIsValid()
    {
        Assert.True(DatapadTexts.IsValidBody(new string('x', DatapadTexts.MaximumBodyLength)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    [InlineData("Null\0character")]
    public void BlankOrUnstorableBodyIsInvalid(string? body)
    {
        Assert.False(DatapadTexts.IsValidBody(body));
    }

    [Fact]
    public void BodyLongerThanTheMaximumIsInvalid()
    {
        Assert.False(DatapadTexts.IsValidBody(new string('x', DatapadTexts.MaximumBodyLength + 1)));
    }
}
