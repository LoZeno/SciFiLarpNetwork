namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>
/// The lock of a message in one view of one breached inbox (WEBFORM-12). A message opens with its inbox unless its own level
/// is higher, or its owner hid it from the view: hiding makes it one level harder than the message and the inbox.
/// </summary>
/// <param name="OwnLevel">The level the message was sent with. It never changes.</param>
/// <param name="IsHidden">Hiding cannot be undone.</param>
/// <param name="InboxLevels">Every level of the inbox, oldest first; at least one.</param>
public sealed record MessageLock(
    int OwnLevel,
    bool IsHidden,
    DateTimeOffset SentAtUtc,
    IReadOnlyList<InboxLevelStep> InboxLevels)
{
    /// <summary>
    /// The level that protects the message now. While the message is locked in an open inbox, it is the level of its
    /// challenge.
    /// </summary>
    public int Level => LevelIn(InboxLevels[^1]);

    /// <summary>Whether a hacker who is in the inbox can read the message.</summary>
    /// <param name="inboxOpenings">The versions of the inbox at which the hacker got into it, in this breach.</param>
    /// <param name="hacks">The hacker's successes against the message in this view, in this breach.</param>
    public bool IsOpenTo(IReadOnlyCollection<long> inboxOpenings, IReadOnlyCollection<MessageHack> hacks) =>
        IsHidden
            ? hacks.Any(hack => hack.Level > OwnLevel && !IsRaisedSince(hack.InboxVersion))
            : hacks.Count > 0 || inboxOpenings.Any(IsOpenedWithInbox);

    private int LevelIn(InboxLevelStep inbox) => Math.Max(OwnLevel, inbox.Level) + (IsHidden ? 1 : 0);

    private bool IsRaisedSince(long inboxVersion) =>
        InboxLevels.Zip(InboxLevels.Skip(1), (Before, After) => (Before, After))
            .Any(change => change.After.Version > inboxVersion && LevelIn(change.After) > LevelIn(change.Before));

    /// <summary>
    /// Whether the inbox was at least as hard as the message at some moment when both were in front of the hacker. A level
    /// lowered later closes nothing, and a raised one ends what this opening of the inbox gave.
    /// </summary>
    private bool IsOpenedWithInbox(long openedVersion)
    {
        var index = Math.Max(InboxLevels.Count(step => step.Version <= openedVersion), 1) - 1;
        do
        {
            var isLast = index == InboxLevels.Count - 1;
            if (OwnLevel <= InboxLevels[index].Level && (isLast || InboxLevels[index + 1].SinceUtc >= SentAtUtc))
            {
                return true;
            }

            index++;
        }
        while (index < InboxLevels.Count && InboxLevels[index].Level <= InboxLevels[index - 1].Level);

        return false;
    }
}
