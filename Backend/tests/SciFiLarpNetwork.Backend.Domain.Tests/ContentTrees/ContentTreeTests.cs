using SciFiLarpNetwork.Backend.Domain.ContentTrees;

namespace SciFiLarpNetwork.Backend.Tests.Domain.ContentTrees;

public sealed class ContentTreeTests
{
    private static readonly Guid Reports = Guid.NewGuid();
    private static readonly Guid Secret = Guid.NewGuid();
    private static readonly Guid Memo = Guid.NewGuid();

    /// <summary>Reports (level 0) holds Secret (level 3), which holds the file Memo (level 1).</summary>
    private static readonly ContentNode[] Tree =
    [
        Folder(Reports, null, "Reports", 0),
        Folder(Secret, Reports, "Secret", 3),
        File(Memo, Secret, "Memo", 1)
    ];

    [Theory]
    [InlineData("A")]
    [InlineData("  Logs  ")]
    [InlineData("Ünïcödé")]
    public void NameOfOneTo128CharactersIsValid(string name)
    {
        Assert.True(ContentTree.IsValidName(name));
    }

    [Fact]
    public void NameOfExactly128CharactersIsValid()
    {
        Assert.True(ContentTree.IsValidName(new string('a', ContentTree.MaximumNameLength)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Tab\there")]
    [InlineData("Line\nbreak")]
    public void BlankOrControlCharacterNameIsInvalid(string? name)
    {
        Assert.False(ContentTree.IsValidName(name));
    }

    [Fact]
    public void NameLongerThan128CharactersIsInvalid()
    {
        Assert.False(ContentTree.IsValidName(new string('a', ContentTree.MaximumNameLength + 1)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(int.MaxValue, true)]
    [InlineData(-1, false)]
    public void LevelIsZeroOrMore(int level, bool isValid)
    {
        Assert.Equal(isValid, ContentTree.IsValidLevel(level));
    }

    [Fact]
    public void NormalizeIgnoresCaseSpacesAndCompatibilityForms()
    {
        Assert.Equal(ContentTree.Normalize("Ｌｏｇｓ"), ContentTree.Normalize("  logs "));
    }

    [Fact]
    public void NewFileInAFolderHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(Tree, File(Guid.NewGuid(), Reports, "Logs", 0)));
    }

    [Fact]
    public void NewFolderAtTheTopHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(Tree, Folder(Guid.NewGuid(), null, "Archive", 0)));
    }

    [Fact]
    public void ParentThatDoesNotExistIsAnUnknownFolder()
    {
        Assert.Equal(ContentTreeProblem.UnknownFolder, ContentTree.CheckPlacement(Tree, File(Guid.NewGuid(), Guid.NewGuid(), "Logs", 0)));
    }

    [Fact]
    public void FileAsParentIsAnUnknownFolder()
    {
        Assert.Equal(ContentTreeProblem.UnknownFolder, ContentTree.CheckPlacement(Tree, File(Guid.NewGuid(), Memo, "Logs", 0)));
    }

    [Fact]
    public void FolderMovedIntoItsSubfolderIsRefused()
    {
        Assert.Equal(ContentTreeProblem.MoveIntoItself, ContentTree.CheckPlacement(Tree, Folder(Reports, Secret, "Reports", 0)));
    }

    [Fact]
    public void FolderPlacedIntoItselfIsRefusedAsAMoveIntoItself()
    {
        Assert.Equal(ContentTreeProblem.MoveIntoItself, ContentTree.CheckPlacement(Tree, Folder(Reports, Reports, "Reports", 0)));
    }

    [Fact]
    public void FolderMovedIntoADeepDescendantIsRefused()
    {
        var deepest = Guid.NewGuid();
        ContentNode[] tree = [.. Tree, Folder(deepest, Secret, "Deeper", 0)];

        Assert.Equal(ContentTreeProblem.MoveIntoItself, ContentTree.CheckPlacement(tree, Folder(Reports, deepest, "Reports", 0)));
    }

    [Fact]
    public void FolderMovedToTheTopHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(Tree, Folder(Secret, null, "Secret", 3)));
    }

    [Fact]
    public void FileMovedToAnotherFolderHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(Tree, File(Memo, Reports, "Memo", 1)));
    }

    [Fact]
    public void SameNameInTheSameFolderIsRefusedWhateverTheKind()
    {
        Assert.Equal(ContentTreeProblem.NameAlreadyUsed, ContentTree.CheckPlacement(Tree, Folder(Guid.NewGuid(), Secret, "MEMO", 0)));
    }

    [Fact]
    public void SameNameAtTheTopIsRefused()
    {
        Assert.Equal(ContentTreeProblem.NameAlreadyUsed, ContentTree.CheckPlacement(Tree, File(Guid.NewGuid(), null, "reports", 0)));
    }

    [Fact]
    public void SameNameInAnotherFolderHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(Tree, File(Guid.NewGuid(), Reports, "Memo", 0)));
    }

    [Fact]
    public void RenamingANodeToItsOwnNameHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(Tree, File(Memo, Secret, "memo", 2)));
    }

    [Fact]
    public void NewNodeInAFullTreeIsTooMany()
    {
        Assert.Equal(ContentTreeProblem.TooManyNodes, ContentTree.CheckPlacement(FullTree(), File(Guid.NewGuid(), null, "One more", 0)));
    }

    [Fact]
    public void NewNodeInATreeOneBelowTheLimitHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None,
            ContentTree.CheckPlacement(FullTree()[1..], File(Guid.NewGuid(), null, "Last one", 0)));
    }

    [Fact]
    public void EditingANodeInAFullTreeHasNoProblem()
    {
        var tree = FullTree();

        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckPlacement(tree, tree[0] with { NormalizedName = "RENAMED" }));
    }

    [Fact]
    public void RemovingAFolderWithContentIsRefused()
    {
        Assert.Equal(ContentTreeProblem.FolderNotEmpty, ContentTree.CheckRemoval(Tree, Secret));
    }

    [Fact]
    public void RemovingAFileHasNoProblem()
    {
        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckRemoval(Tree, Memo));
    }

    [Fact]
    public void RemovingAnEmptyFolderHasNoProblem()
    {
        var empty = Guid.NewGuid();

        Assert.Equal(ContentTreeProblem.None, ContentTree.CheckRemoval([.. Tree, Folder(empty, null, "Empty", 0)], empty));
    }

    [Fact]
    public void NodeAboveItsParentsOpeningLevelIsAGateAndOthersInheritTheLevel()
    {
        var expected = new Dictionary<Guid, ContentNodeGate>
        {
            [Reports] = new(Reports, 2, false),
            [Secret] = new(Secret, 2, true),
            [Memo] = new(Memo, 3, false)
        };

        Assert.Equivalent(expected, ContentTree.Gates(Tree, rootLevel: 2), strict: true);
    }

    [Fact]
    public void NodeAtTheSameLevelAsItsParentIsNotAGate()
    {
        var file = Guid.NewGuid();

        Assert.Equivalent(new ContentNodeGate(file, 4, false), ContentTree.Gates([File(file, null, "Log", 4)], rootLevel: 4)[file]);
    }

    [Fact]
    public void LowerLevelBelowAGateStillOpensAtTheGateLevel()
    {
        var gates = ContentTree.Gates(Tree, rootLevel: 0);

        Assert.Equal(new ContentNodeGate(Memo, 3, false), gates[Memo]);
    }

    [Fact]
    public void VeryDeepTreeDoesNotExhaustTheStack()
    {
        const int depth = 100_000;
        var nodes = new List<ContentNode>(depth);
        Guid? parent = null;
        for (var index = 0; index < depth; index++)
        {
            var id = Guid.NewGuid();
            nodes.Add(Folder(id, parent, "F", index));
            parent = id;
        }

        Assert.Equal(depth, ContentTree.Gates(nodes, rootLevel: 0).Count);
    }

    [Fact]
    public void MoveCheckInAVeryDeepTreeDoesNotExhaustTheStack()
    {
        const int depth = 100_000;
        var nodes = new List<ContentNode>(depth);
        Guid? parent = null;
        for (var index = 0; index < depth; index++)
        {
            var id = Guid.NewGuid();
            nodes.Add(Folder(id, parent, "F", 0));
            parent = id;
        }

        Assert.Equal(ContentTreeProblem.MoveIntoItself, ContentTree.CheckPlacement(nodes, nodes[0] with { ParentId = parent }));
    }

    private static ContentNode[] FullTree() =>
        [.. Enumerable.Range(0, ContentTree.MaximumNodes).Select(index => File(Guid.NewGuid(), null, $"File {index}", 0))];

    private static ContentNode Folder(Guid id, Guid? parentId, string name, int level) =>
        new(id, ContentNodeKind.Folder, parentId, ContentTree.Normalize(name), level);

    private static ContentNode File(Guid id, Guid? parentId, string name, int level) =>
        new(id, ContentNodeKind.File, parentId, ContentTree.Normalize(name), level);
}
