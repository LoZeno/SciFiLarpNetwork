using System.Text.Json;
using SciFiLarpNetwork.Common.Localization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.Tests.Localization;

public sealed class ApiErrorMessagesTests
{
    private static readonly string[] RosterErrorCodes =
    [
        "errors.invalidEmail",
        "errors.invalidPhone",
        "errors.invalidNotes",
        "errors.invalidPlayerType",
        "errors.invalidCharacterText",
        "errors.invalidExperiencePoints",
        "errors.invalidCharacterStatus",
        "errors.deathDateRequired",
        "errors.playerInactive",
        "errors.playerNotInactive",
        "errors.characterNotArchivable",
        "errors.archived",
        "errors.unknownNetwork",
        "errors.defaultNetworkNotSelectable",
        "errors.disabledNetworkNotSelectable",
        "errors.unknownStat",
        "errors.invalidStatValue",
        "errors.invalidStatName",
        "errors.invalidStatType",
        "errors.invalidQrIdentifier",
        "errors.statArchived",
        "errors.noCharactersSelected",
        "errors.tooManyCharacters",
        "errors.unknownCharacters",
        "errors.cardRenderingFailed",
        "errors.invalidCardTemplate",
        "errors.cardTemplateTooLarge",
        "errors.cardTemplateNotSaved",
        "errors.defaultNetworkRequired",
        "errors.duplicateInbox",
        "errors.duplicateNetwork",
        "errors.inboxNameAlreadyUsed",
        "errors.inboxNetworkNotHeld",
        "errors.invalidCharacterKind",
        "errors.invalidInboxName",
        "errors.invalidCategoryName",
        "errors.speciesArchived",
        "errors.characterTypeArchived",
        "errors.invalidTalentLimit",
        "errors.baselineTalentArchived",
        "errors.invalidBaselineSkills",
        "errors.baselineSkillArchived",
        "errors.baselineSkillBought",
        "errors.unknownSpecies",
        "errors.unknownCharacterType",
        "errors.baselineTalentInUse",
        "errors.talentPrerequisitesNotMet",
        "errors.requiredByOtherTalents",
        "errors.talentPrerequisitesLost",
        "errors.talentLimitExceeded"
    ];

    private static readonly string[] EventErrorCodes =
    [
        "errors.invalidDescription",
        "errors.invalidExperienceValue",
        "errors.awardNotAllowed",
        "errors.eventClosed",
        "errors.eventNotClosed",
        "errors.duplicateDate",
        "errors.unknownDay",
        "errors.dayHasParticipants",
        "errors.dayExperienceGiven",
        "errors.participantHasExperience",
        "errors.noDaysSelected",
        "errors.unknownCharacter",
        "errors.characterNotActive",
        "errors.alreadyRegistered",
        "errors.notRegistered",
        "errors.invalidExperienceChange",
        "errors.experienceOutOfRange",
        "errors.noParticipants"
    ];

    private static readonly string[] MessageErrorCodes =
    [
        "errors.invalidMessageId",
        "errors.invalidMessageTitle",
        "errors.invalidMessageBody",
        "errors.noRecipients",
        "errors.tooManyRecipients",
        "errors.unknownInboxes",
        "errors.closedSenderInbox",
        "errors.archivedCharacters",
        "errors.unknownReplySource",
        "errors.messageIdInUse"
    ];

    private static readonly string[] DatapadAndMediaErrorCodes =
    [
        "errors.invalidMediaOrigin",
        "errors.invalidDatapadId",
        "errors.invalidDatapadAccessCode",
        "errors.datapadAccessCodeAlreadyUsed",
        "errors.invalidDatapadHackingDifficulty",
        "errors.datapadIdInUse",
        "errors.invalidDatapadFolderName",
        "errors.invalidDatapadFileTitle",
        "errors.invalidDatapadFileBody",
        "errors.invalidEncryptionLevel",
        "errors.unknownDatapadFolder",
        "errors.datapadNameUsedInFolder",
        "errors.datapadMoveIntoItself",
        "errors.tooManyDatapadItems",
        "errors.datapadFolderNotEmpty",
        "errors.datapadRestoreLowersLevel",
        "errors.tooManyDatapadFileMedia",
        "errors.noDatapadsSelected",
        "errors.invalidDatapadCopyCount",
        "errors.tooManyDatapadCards",
        "errors.unknownDatapads",
        "errors.datapadArchived",
        "errors.datapadPrintIdInUse"
    ];

    /// <summary>
    /// Codes only the player messaging, contacts, datapad, device and network sign-in endpoints send, or only the web client
    /// shows; the Management app never receives them. It repeats a request id only with the same content, so
    /// <c>errors.requestIdInUse</c> is one of them.
    /// </summary>
    private static readonly string[] CodesTheManagementAppNeverReceives =
    [
        "errors.hackingNotAllowed",
        "errors.plugNotAccepted",
        "errors.plugUnknown",
        "errors.plugArchived",
        "errors.plugExhausted",
        "errors.challengeRunning",
        "errors.challengeCooldown",
        "errors.challengeTargetChanged",
        "errors.nothingToTrack",
        "errors.challengeKeysMissing",
        "errors.tooManyChallenges",
        "errors.tooManyChallengeRequests",
        "errors.plugNotApplicable",
        "errors.invalidAddresses",
        "errors.noSenderInbox",
        "errors.deviceNotRegistered",
        "errors.deviceNetworkNotAllowed",
        "errors.deviceAlreadyRegistered",
        "errors.invalidDeviceName",
        "errors.deviceNameAlreadyUsed",
        "errors.tooManyRegistrationAttempts",
        "errors.signInNotRecognised",
        "errors.signInNotActive",
        "errors.signInPasswordNotRecognised",
        "errors.invalidSignInUserName",
        "errors.invalidSignInPassword",
        "errors.signInUserNameAlreadyUsed",
        "errors.signInCredentialsNotSaved",
        "errors.signInNotRegisteredToday",
        "errors.signInNetworkNotAllowed",
        "errors.characterSessionEnded",
        "errors.characterSkillRequired",
        "errors.invalidContactAddress",
        "errors.playerMediaNotAllowed",
        "errors.contactAlreadyExists",
        "errors.tooManyContacts",
        "errors.changedOnAnotherDevice",
        "errors.removalChangedOnAnotherDevice",
        "errors.requestIdInUse",
        "errors.invalidStorageName",
        "errors.invalidStorageBody",
        "errors.storageNameUsedInFolder",
        "errors.unknownStorageFolder",
        "errors.storageMoveIntoItself",
        "errors.storageFolderNotEmpty",
        "errors.storageFull",
        "errors.contactNotFound",
        "errors.contactCanBeLinked",
        "errors.attachmentNotFound",
        "errors.codeNotRecognized",
        "errors.notADatapad",
        "errors.notAnItem",
        "errors.notASubstance",
        "errors.substanceNotIdentifiable",
        "errors.tooManyAccessCodeAttempts",
        "errors.datapadNoLongerWorks",
        "errors.datapadReadOnly",
        "errors.datapadFull",
        "errors.datapadEncrypted",
        "errors.breachEnded",
        "errors.networkNotBreached",
        "errors.nodeProtected",
        "errors.nodeNotOpen",
        "errors.breachFileGone",
        "errors.breachFileLocked",
        "errors.breachMessageGone",
        "errors.breachMessageLocked",
        "errors.breachStoryGone",
        "errors.breachStoryLocked",
        "errors.plantingNotAllowed",
        "errors.plantingLocked",
        "errors.plantedStoryLive",
        "errors.invalidByline",
        "errors.tooManyAnalysisAttempts",
        "errors.analysisStopped",
        "errors.identificationStopped",
        "errors.tooManyIdentifications",
        "errors.encryptionRequestNotFound",
        "errors.encryptionRequestExpired",
        "errors.encryptionLevelNotAllowed",
        "errors.encryptionProofInvalid",
        "errors.encryptionLevelsChanged",
        "errors.encryptionLevelTooLow",
        "errors.encryptionTooEarly",
        "errors.encryptionContentGrew",
        "errors.encryptionNeeded",
        "errors.attachmentLevelsChanged",
        "errors.copyLessProtected"
    ];

    private static readonly string[] Locales = ["en", "it"];

    public static TheoryData<string> ServerErrorCodes
    {
        get
        {
            using var stream = typeof(LocalizationCatalog).Assembly
                .GetManifestResourceStream("SciFiLarpNetwork.Common.Localization.en.json")
                ?? throw new InvalidOperationException("The English localization resource is missing.");
            var keys = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!.Keys;
            return new(keys.Where(key => key.StartsWith("errors.", StringComparison.Ordinal))
                .Except(CodesTheManagementAppNeverReceives)
                .Order(StringComparer.Ordinal));
        }
    }

    public static TheoryData<string, string> DatapadAndMediaErrorsInEveryLocale =>
        new(DatapadAndMediaErrorCodes.SelectMany(code => Locales.Select(locale => (code, locale))));

    public static TheoryData<string, string> RosterErrorsInEveryLocale =>
        new(RosterErrorCodes.SelectMany(code => Locales.Select(locale => (code, locale))));

    public static TheoryData<string, string> EventErrorsInEveryLocale =>
        new(EventErrorCodes.SelectMany(code => Locales.Select(locale => (code, locale))));

    public static TheoryData<string, string> MessageErrorsInEveryLocale =>
        new(MessageErrorCodes.SelectMany(code => Locales.Select(locale => (code, locale))));

    [Theory]
    [MemberData(nameof(ServerErrorCodes))]
    public void EveryLocalizedServerErrorIsAKnownCode(string code)
    {
        var localizer = new JsonLocalizer();

        Assert.Equal(localizer.Translate(code, "en"), localizer.TranslateApiError(code, "en"));
    }

    [Fact]
    public void CodesTheManagementAppNeverReceivesFallBackToTheGenericMessage()
    {
        var localizer = new JsonLocalizer();

        Assert.All(
            CodesTheManagementAppNeverReceives,
            code => Assert.Equal(localizer.Translate("errors.requestFailed", "en"), localizer.TranslateApiError(code, "en")));
    }

    [Theory]
    [MemberData(nameof(RosterErrorsInEveryLocale))]
    public void RosterErrorShowsItsOwnMessage(string code, string locale)
    {
        var localizer = new JsonLocalizer();

        Assert.DoesNotContain(localizer.TranslateApiError(code, locale), (string[])[localizer.Translate("errors.requestFailed", locale), code]);
    }

    [Theory]
    [MemberData(nameof(EventErrorsInEveryLocale))]
    public void EventErrorShowsItsOwnMessage(string code, string locale)
    {
        var localizer = new JsonLocalizer();

        Assert.DoesNotContain(localizer.TranslateApiError(code, locale), (string[])[localizer.Translate("errors.requestFailed", locale), code]);
    }

    [Theory]
    [MemberData(nameof(MessageErrorsInEveryLocale))]
    public void MessageErrorShowsItsOwnMessage(string code, string locale)
    {
        var localizer = new JsonLocalizer();

        Assert.DoesNotContain(localizer.TranslateApiError(code, locale), (string[])[localizer.Translate("errors.requestFailed", locale), code]);
    }

    [Theory]
    [MemberData(nameof(DatapadAndMediaErrorsInEveryLocale))]
    public void DatapadAndMediaErrorShowsItsOwnMessage(string code, string locale)
    {
        var localizer = new JsonLocalizer();

        Assert.DoesNotContain(localizer.TranslateApiError(code, locale), (string[])[localizer.Translate("errors.requestFailed", locale), code]);
    }
}
