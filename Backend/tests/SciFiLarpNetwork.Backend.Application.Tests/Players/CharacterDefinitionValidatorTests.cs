using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Tests.Application.Players;

public sealed class CharacterDefinitionValidatorTests
{
    private static readonly Guid Rim = Guid.NewGuid();
    private static readonly Guid Belt = Guid.NewGuid();

    public static TheoryData<CharacterDefinition, RosterOutcome> InvalidDefinitions => new()
    {
        { Named(" "), RosterOutcome.InvalidName },
        { Named("Kira") with { Title = new string('t', 65) }, RosterOutcome.InvalidCharacterText },
        { Named("Kira") with { Species = new string('s', 65) }, RosterOutcome.InvalidCategoryName },
        { Named("Kira") with { Gender = new string('g', 65) }, RosterOutcome.InvalidCharacterText },
        { Named("Kira") with { CharacterType = new string('y', 65) }, RosterOutcome.InvalidCategoryName },
        { Named("Kira") with { Species = "a\0b" }, RosterOutcome.InvalidCategoryName },
        { Named("Kira") with { Gender = new string('g', 65), Species = new string('s', 65) }, RosterOutcome.InvalidCharacterText },
        { Named("Kira") with { CharacterType = new string('y', 65), ExperiencePoints = -1 }, RosterOutcome.InvalidCategoryName },
        { Named("Kira") with { ExperiencePoints = -1 }, RosterOutcome.InvalidExperiencePoints },
        { Named("Kira") with { Status = (CharacterStatus)99 }, RosterOutcome.InvalidCharacterStatus },
        { Named("Kira") with { Status = CharacterStatus.Dead }, RosterOutcome.DeathDateRequired },
        { Named(" ") with { ExperiencePoints = -1 }, RosterOutcome.InvalidName },
        { Named("Kira") with { Kind = (CharacterKind)9 }, RosterOutcome.InvalidCharacterKind },
        { Named("Kira") with { Kind = CharacterKind.Pc, HasDefaultNetwork = false }, RosterOutcome.DefaultNetworkRequired },
        { Named("Kira") with { NetworkIds = [Rim, Rim] }, RosterOutcome.DuplicateNetwork },
        { Named("Kira") with { Inboxes = [Inbox(Rim, "kira"), Inbox(Rim, "vex")] }, RosterOutcome.DuplicateInbox },
        { Named("Kira") with { Inboxes = [Inbox(Rim, "ab")] }, RosterOutcome.InvalidInboxName },
        { Named("Kira") with { Inboxes = [Inbox(Rim, "kira tarn")] }, RosterOutcome.InvalidInboxName },
        { Named("Kira") with { Inboxes = [Inbox(Rim, new string('k', 33))] }, RosterOutcome.InvalidInboxName },
        { Named("Kira") with { Inboxes = [Inbox(Rim, "kira") with { ProtectionLevel = -1 }] }, RosterOutcome.InvalidProtectionLevel }
    };

    public static TheoryData<CharacterDefinition> ValidDefinitions => new()
    {
        Named("Kira"),
        Named("Kira") with { Status = CharacterStatus.Retired },
        Named("Kira") with { Status = CharacterStatus.Dead, DeathDate = new DateOnly(2026, 11, 1) },
        Named("Kira") with { Kind = CharacterKind.Npc, HasDefaultNetwork = false },
        Named("Kira") with { Kind = null, HasDefaultNetwork = false },
        Named("Kira") with { NetworkIds = [Rim, Belt], Inboxes = [Inbox(Rim, " Kira "), Inbox(Belt, "kira")] },
        Named("Kira") with { Inboxes = [Inbox(Rim, "kira") with { ProtectionLevel = 0 }] },
        Named("Kira") with { Inboxes = [Inbox(Rim, "kira") with { ProtectionLevel = 7 }] }
    };

    public static TheoryData<CharacterDefinition, RosterOutcome> InvalidCreations => new()
    {
        { Named("Kira") with { Status = CharacterStatus.Retired }, RosterOutcome.InvalidCharacterStatus },
        { Named("Kira") with { Status = CharacterStatus.Dead, DeathDate = new DateOnly(2026, 11, 1) }, RosterOutcome.InvalidCharacterStatus },
        { Named("Kira") with { Status = CharacterStatus.Dead }, RosterOutcome.DeathDateRequired },
        { Named(" ") with { Status = CharacterStatus.Retired }, RosterOutcome.InvalidName }
    };

    public static TheoryData<NewCharacterStat, RosterOutcome> InvalidNewStats => new()
    {
        { new NewCharacterStat(" ", CharacterStatType.Number, 1, null), RosterOutcome.InvalidStatName },
        { new NewCharacterStat("Rank", (CharacterStatType)9, 1, null), RosterOutcome.InvalidStatType },
        { new NewCharacterStat("Rank", CharacterStatType.Number, -1, null), RosterOutcome.InvalidStatValue },
        { new NewCharacterStat("Rank", CharacterStatType.Number, null, "high"), RosterOutcome.InvalidStatValue },
        { new NewCharacterStat("Rank", CharacterStatType.Text, null, new string('x', 65)), RosterOutcome.InvalidStatValue }
    };

    [Theory]
    [MemberData(nameof(InvalidDefinitions))]
    public void InvalidDefinitionIsRejectedWithItsFirstFailedCheck(CharacterDefinition definition, RosterOutcome expected) =>
        Assert.Equal(expected, CharacterDefinitionValidator.Validate(definition));

    [Theory]
    [MemberData(nameof(ValidDefinitions))]
    public void DefinitionInAnyStatusWithItsRequiredDetailsIsValid(CharacterDefinition definition) =>
        Assert.Null(CharacterDefinitionValidator.Validate(definition));

    [Theory]
    [MemberData(nameof(InvalidCreations))]
    public void NewCharacterMustBeValidAndActive(CharacterDefinition definition, RosterOutcome expected) =>
        Assert.Equal(expected, CharacterDefinitionValidator.ValidateCreation(definition));

    [Fact]
    public void ActiveDefinitionIsValidForCreation() =>
        Assert.Null(CharacterDefinitionValidator.ValidateCreation(Named("Kira")));

    [Theory]
    [MemberData(nameof(InvalidNewStats))]
    public void InvalidNewStatIsRejected(NewCharacterStat newStat, RosterOutcome expected) =>
        Assert.Equal(expected, CharacterDefinitionValidator.ValidateNewStats([newStat]));

    [Fact]
    public void NewStatsOfEachTypeAreValid() =>
        Assert.Null(CharacterDefinitionValidator.ValidateNewStats(
        [
            new NewCharacterStat("Rank", CharacterStatType.Number, 3, null),
            new NewCharacterStat("Homeworld", CharacterStatType.Text, null, "Corellia")
        ]));

    private static InboxInput Inbox(Guid networkId, string name) => new(networkId, IsOpen: true, name);

    private static CharacterDefinition Named(string name) =>
        new(name, null, null, null, null, 0, CharacterStatus.Active, null, null, true, [], [], [], []);
}
