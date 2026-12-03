using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Application.Datapads;

public sealed class DatapadValidatorTests
{
    private static readonly DatapadDefinition Datapad = new("Captain's log", "A battered datapad.", "ABC123", 2);
    private static readonly DatapadFolderDefinition Folder = new(null, "Reports", 0);
    private static readonly DatapadFileDefinition File = new(Guid.NewGuid(), "Memo", "# Memo\n\nRun.", 3);

    public static TheoryData<DatapadDefinition, bool, DatapadOutcome?> DatapadCases => new()
    {
        { Datapad, true, null },
        { Datapad, false, null },
        { Datapad with { Description = null, HackingDifficulty = 0 }, false, null },
        { Datapad with { AccessCode = "  " }, true, null },
        { Datapad with { AccessCode = null }, true, null },
        { Datapad with { AccessCode = "abc123" }, false, null },
        { Datapad with { AccessCode = "  " }, false, DatapadOutcome.InvalidAccessCode },
        { Datapad with { AccessCode = null }, false, DatapadOutcome.InvalidAccessCode },
        { Datapad with { AccessCode = "ABC12" }, true, DatapadOutcome.InvalidAccessCode },
        { Datapad with { AccessCode = "ABC-123" }, true, DatapadOutcome.InvalidAccessCode },
        { Datapad with { Name = "  " }, true, DatapadOutcome.InvalidName },
        { Datapad with { Name = new string('a', 65) }, true, DatapadOutcome.InvalidName },
        { Datapad with { Description = new string('a', 4001) }, true, DatapadOutcome.InvalidDescription },
        { Datapad with { HackingDifficulty = -1 }, true, DatapadOutcome.InvalidHackingDifficulty }
    };

    public static TheoryData<DatapadFolderDefinition, DatapadOutcome?> FolderCases => new()
    {
        { Folder, null },
        { Folder with { ParentFolderId = Guid.NewGuid(), EncryptionLevel = 9 }, null },
        { Folder with { Name = " " }, DatapadOutcome.InvalidFolderName },
        { Folder with { Name = new string('a', 129) }, DatapadOutcome.InvalidFolderName },
        { Folder with { Name = "bad\tname" }, DatapadOutcome.InvalidFolderName },
        { Folder with { EncryptionLevel = -1 }, DatapadOutcome.InvalidEncryptionLevel }
    };

    public static TheoryData<DatapadFileDefinition, DatapadOutcome?> FileCases => new()
    {
        { File, null },
        { File with { ParentFolderId = null, EncryptionLevel = 0 }, null },
        { File with { Body = new string('a', 20000) }, null },
        { File with { Title = "" }, DatapadOutcome.InvalidFileTitle },
        { File with { Title = new string('a', 129) }, DatapadOutcome.InvalidFileTitle },
        { File with { Body = "  " }, DatapadOutcome.InvalidBody },
        { File with { Body = new string('a', 20001) }, DatapadOutcome.InvalidBody },
        { File with { Body = "bad\0text" }, DatapadOutcome.InvalidBody },
        { File with { EncryptionLevel = -1 }, DatapadOutcome.InvalidEncryptionLevel }
    };

    [Theory]
    [MemberData(nameof(DatapadCases))]
    public void ValidatesEveryTypedDatapadDetail(DatapadDefinition definition, bool isCreation, DatapadOutcome? expected)
    {
        Assert.Equal(expected, DatapadValidator.Validate(definition, isCreation));
    }

    [Theory]
    [MemberData(nameof(FolderCases))]
    public void ValidatesEveryTypedFolderDetail(DatapadFolderDefinition definition, DatapadOutcome? expected)
    {
        Assert.Equal(expected, DatapadValidator.Validate(definition));
    }

    [Theory]
    [MemberData(nameof(FileCases))]
    public void ValidatesEveryTypedFileDetail(DatapadFileDefinition definition, DatapadOutcome? expected)
    {
        Assert.Equal(expected, DatapadValidator.Validate(definition));
    }
}
