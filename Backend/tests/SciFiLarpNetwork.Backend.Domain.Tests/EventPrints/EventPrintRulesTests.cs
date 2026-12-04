using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Domain.EventPrints;

public sealed class EventPrintRulesTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(EventPrintRules.MaxCopies)]
    public void CopyCountFromOneToFiftyIsValid(int copies) =>
        Assert.True(EventPrintRules.IsValidCopyCount(copies));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(EventPrintRules.MaxCopies + 1)]
    public void CopyCountOutsideOneToFiftyIsInvalid(int copies) =>
        Assert.False(EventPrintRules.IsValidCopyCount(copies));

    [Theory]
    [InlineData(CopySubjectKind.Item, SubstanceRole.Ingredient, EventPrintGroup.Items)]
    [InlineData(CopySubjectKind.Substance, SubstanceRole.Ingredient, EventPrintGroup.Ingredients)]
    [InlineData(CopySubjectKind.Substance, SubstanceRole.Medicine, EventPrintGroup.Substances)]
    [InlineData(CopySubjectKind.Substance, SubstanceRole.Toxin, EventPrintGroup.Substances)]
    [InlineData(CopySubjectKind.Substance, SubstanceRole.Drug, EventPrintGroup.Substances)]
    [InlineData(CopySubjectKind.Datapad, SubstanceRole.Ingredient, EventPrintGroup.Datapads)]
    public void SubjectPrintsInTheGroupOfItsCard(CopySubjectKind kind, SubstanceRole role, EventPrintGroup group) =>
        Assert.Equal(group, EventPrintRules.GroupOf(kind, role));

    [Theory]
    [InlineData(EventPrintGroup.Items, CopySubjectKind.Item)]
    [InlineData(EventPrintGroup.Ingredients, CopySubjectKind.Substance)]
    [InlineData(EventPrintGroup.Substances, CopySubjectKind.Substance)]
    [InlineData(EventPrintGroup.Datapads, CopySubjectKind.Datapad)]
    public void GroupPrintsSubjectsOfOneKind(EventPrintGroup group, CopySubjectKind kind) =>
        Assert.Equal(kind, EventPrintRules.KindOf(group));

    [Fact]
    public void UnknownKindHasNoGroup() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => EventPrintRules.GroupOf((CopySubjectKind)99, SubstanceRole.Medicine));

    [Fact]
    public void UnknownGroupHasNoKind() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => EventPrintRules.KindOf((EventPrintGroup)99));

    [Fact]
    public void NoEntriesMakeNoParts() =>
        Assert.Empty(EventPrintRules.SplitIntoParts<int>([], copies => copies));

    [Fact]
    public void EntriesUpToTwoHundredCardsMakeOnePart() =>
        Assert.Equal([[50, 50, 50, 50]], EventPrintRules.SplitIntoParts<int>([50, 50, 50, 50], copies => copies));

    [Fact]
    public void PartEndsBeforeAnEntryThatWouldNotFit() =>
        Assert.Equal([[50, 50, 50, 40], [20, 1]], EventPrintRules.SplitIntoParts<int>([50, 50, 50, 40, 20, 1], copies => copies));

    [Fact]
    public void EveryPartHoldsAtMostTwoHundredCards() =>
        Assert.All(EventPrintRules.SplitIntoParts<int>([.. Enumerable.Repeat(37, 30)], copies => copies),
            part => Assert.InRange(part.Sum(), 1, EventPrintRules.MaxCardsPerPart));

    [Fact]
    public void SameLinesGiveTheSameFingerprint()
    {
        var medkit = Guid.NewGuid();

        Assert.Equal(EventPrintRules.Fingerprint([(medkit, 2)]), EventPrintRules.Fingerprint([(medkit, 2)]));
    }

    [Fact]
    public void OtherCopiesGiveAnotherFingerprint()
    {
        var medkit = Guid.NewGuid();

        Assert.NotEqual(EventPrintRules.Fingerprint([(medkit, 2)]), EventPrintRules.Fingerprint([(medkit, 3)]));
    }

    [Fact]
    public void AnotherOrderGivesAnotherFingerprint()
    {
        var (medkit, scanner) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.NotEqual(EventPrintRules.Fingerprint([(medkit, 1), (scanner, 1)]),
            EventPrintRules.Fingerprint([(scanner, 1), (medkit, 1)]));
    }
}
