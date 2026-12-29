namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>
/// What a character's won challenges and own encryptions open in a tree, by the rules of SPEC-37 and SPEC-67. The present
/// levels alone do not tell: raising or moving an opened node closes it, and lowering a level never closes anything. So
/// the changes of the tree are played again from the start, with each success in its place among them.
/// </summary>
public static class ContentTreeAccess
{
    /// <param name="treeId">The <see cref="ContentLevelChange.NodeId"/> of the tree itself.</param>
    /// <param name="characterId">The character whose own encryptions keep nodes open for them.</param>
    /// <param name="changes">Every change of the tree, oldest first.</param>
    /// <param name="hacks">The character's successes that still last.</param>
    /// <returns>
    /// The tree itself and every current node whose parent is open to the character. A node inside a locked one is left out.
    /// </returns>
    public static IReadOnlyDictionary<Guid, ContentNodeAccess> Of(Guid treeId, Guid characterId,
        IReadOnlyCollection<ContentLevelChange> changes, IReadOnlyCollection<ContentNodeHack> hacks)
    {
        var replay = new ContentTreeReplay(treeId, characterId);
        var waiting = new Queue<ContentNodeHack>(hacks.OrderBy(hack => hack.Version));
        foreach (var change in changes)
        {
            while (waiting.TryPeek(out var hack) && hack.Version < change.Version)
            {
                replay.ApplyHack(waiting.Dequeue().NodeId);
            }

            replay.Apply(change);
        }

        foreach (var hack in waiting)
        {
            replay.ApplyHack(hack.NodeId);
        }

        return replay.Reach();
    }
}
