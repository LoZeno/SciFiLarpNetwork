using SciFiLarpNetwork.Management.ViewModels.ContentTrees;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.ContentTrees;

public sealed class ContentTreeStateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reports = Guid.NewGuid();
    private static readonly Guid Archive = Guid.NewGuid();

    /// <summary>Folders "Reports" and "Archive", the file "Memo" in Reports, and the files "zeta" and "Alpha" at the top.</summary>
    private static readonly ContentTreeEntry[] Entries =
    [
        File(Guid.NewGuid(), null, "zeta", 1),
        Folder(Reports, null, "Reports", 2),
        File(Guid.NewGuid(), Reports, "Memo", 3),
        File(Guid.NewGuid(), null, "Alpha", 4),
        Folder(Archive, null, "Archive", 5)
    ];

    [Fact]
    public void ByNameFoldersComeFirstThenFilesEachInNameOrder()
    {
        var roots = new ContentTreeState().Build(Entries, ContentTreeSort.Name);

        Assert.Equal(["Archive", "Reports", "Alpha", "zeta"], roots.Select(node => node.Entry.Name));
    }

    [Fact]
    public void ByCreationFoldersComeFirstThenFilesEachOldestFirst()
    {
        var roots = new ContentTreeState().Build(Entries, ContentTreeSort.CreatedAt);

        Assert.Equal(["Reports", "Archive", "zeta", "Alpha"], roots.Select(node => node.Entry.Name));
    }

    [Fact]
    public void ItemsAreInsideTheirFolder()
    {
        var roots = new ContentTreeState().Build(Entries, ContentTreeSort.Name);

        Assert.Equal(["Memo"], roots.Single(node => node.Id == Reports).Children.Select(node => node.Entry.Name));
    }

    [Fact]
    public void ItemOfAMissingFolderIsShownAtTheTop()
    {
        var roots = new ContentTreeState().Build([File(Guid.NewGuid(), Guid.NewGuid(), "Lost", 1)], ContentTreeSort.Name);

        Assert.Equal(["Lost"], roots.Select(node => node.Entry.Name));
    }

    [Fact]
    public void FoldersStartClosed()
    {
        var roots = new ContentTreeState().Build(Entries, ContentTreeSort.Name);

        Assert.DoesNotContain(roots, node => node.IsExpanded);
    }

    [Fact]
    public void OpenFolderStaysOpenWhenTheTreeIsBuiltAgain()
    {
        var state = new ContentTreeState();
        state.Build(Entries, ContentTreeSort.Name).Single(node => node.Id == Reports).IsExpanded = true;

        var rebuilt = state.Build(Entries, ContentTreeSort.CreatedAt);

        Assert.Equal([Reports], rebuilt.Where(node => node.IsExpanded).Select(node => node.Id));
    }

    [Fact]
    public void ClosedFolderStaysClosedWhenTheTreeIsBuiltAgain()
    {
        var state = new ContentTreeState();
        var reports = state.Build(Entries, ContentTreeSort.Name).Single(node => node.Id == Reports);
        reports.IsExpanded = true;
        reports.IsExpanded = false;

        Assert.Empty(state.ExpandedFolderIds);
    }

    [Fact]
    public void RemovedFolderIsForgotten()
    {
        var state = new ContentTreeState();
        state.Build(Entries, ContentTreeSort.Name).Single(node => node.Id == Reports).IsExpanded = true;

        state.Build([.. Entries.Where(entry => entry.Id != Reports && entry.ParentId != Reports)], ContentTreeSort.Name);

        Assert.Empty(state.ExpandedFolderIds);
    }

    [Fact]
    public void ResetClosesEveryFolder()
    {
        var state = new ContentTreeState();
        state.Build(Entries, ContentTreeSort.Name).Single(node => node.Id == Reports).IsExpanded = true;

        state.Reset();

        Assert.Empty(state.ExpandedFolderIds);
    }

    [Fact]
    public void RevealOpensTheFolderAndEveryFolderAbove()
    {
        var inner = Guid.NewGuid();
        ContentTreeEntry[] entries = [.. Entries, Folder(inner, Reports, "Inner", 6)];
        var state = new ContentTreeState();

        state.Reveal(entries, inner);

        Assert.Equal(new HashSet<Guid> { inner, Reports }, state.ExpandedFolderIds.ToHashSet());
    }

    [Fact]
    public void VeryDeepTreeIsBuiltWithoutExhaustingTheStack()
    {
        const int depth = 50_000;
        var entries = new List<ContentTreeEntry>(depth);
        Guid? parent = null;
        for (var index = 0; index < depth; index++)
        {
            var id = Guid.NewGuid();
            entries.Add(Folder(id, parent, "F", index));
            parent = id;
        }

        var node = new ContentTreeState().Build(entries, ContentTreeSort.Name).Single();
        var count = 1;
        while (node.Children.Count == 1)
        {
            node = node.Children[0];
            count++;
        }

        Assert.Equal(depth, count);
    }

    private static ContentTreeEntry Folder(Guid id, Guid? parentId, string name, int minutes) =>
        new(id, true, parentId, name, Start.AddMinutes(minutes), name);

    private static ContentTreeEntry File(Guid id, Guid? parentId, string name, int minutes) =>
        new(id, false, parentId, name, Start.AddMinutes(minutes), name);
}
