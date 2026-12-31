using JasperFx.Events;
using Marten;
using Marten.Events.Projections;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog;

/// <summary>
/// Writes one entry of the hacking log for each event that game masters should hear about. Removals stored before SPEC-66
/// do not name what was removed, and the log had no entries for them then, so they get none.
/// </summary>
public partial class HackingLogProjection : EventProjection
{
    public HackingLogProjection() => Options.DeleteViewTypeOnTeardown<HackingLogEntryDocument>();

    public override ValueTask ApplyAsync(IDocumentOperations operations, IEvent e, CancellationToken cancellation)
    {
        if (ToEntry(e) is { } entry)
        {
            operations.Store(entry);
        }

        return ValueTask.CompletedTask;
    }

    private static HackingLogEntryDocument? ToEntry(IEvent e) =>
        e.Data switch
        {
            HackingChallengeStarted started => ChallengeEntry(e, started.OccurredAtUtc, HackingLogEntryKind.ChallengeStarted,
                started.Target, started.TargetId, ChallengeFacts.Of(started)) with
            {
                ChallengeId = started.ChallengeId,
                CharacterId = started.CharacterId
            },
            HackingChallengeEnded ended => ChallengeEntry(e, ended.OccurredAtUtc, KindOf(ended.Outcome),
                ended.Target, ended.TargetId, ended.Facts) with
            {
                ChallengeId = ended.ChallengeId,
                CharacterId = ended.CharacterId,
                Failure = ended.Failure
            },
            DatapadItemHacked hacked => new HackingLogEntryDocument(e.Id, e.Sequence, hacked.OccurredAtUtc,
                HackingLogEntryKind.TargetOpened, hacked.Target, hacked.ItemId, hacked.ItemName,
                CatalogNames.Normalize(hacked.ItemName))
            {
                CharacterId = hacked.CharacterId,
                NetworkId = hacked.NetworkId,
                DeviceId = hacked.DeviceId,
                DatapadId = hacked.DatapadId,
                ChallengeId = hacked.ChallengeId,
                Difficulty = hacked.Level
            },
            DatapadFolderRemoved { Name: { } name } removed => ItemEntry(e, removed.OccurredAtUtc,
                HackingLogEntryKind.ItemDeleted, HackingTarget.DatapadFolder, removed.FolderId, name, removed.DatapadId, removed.Player),
            DatapadFileRemoved { Title: { } title } removed => ItemEntry(e, removed.OccurredAtUtc,
                HackingLogEntryKind.ItemDeleted, HackingTarget.DatapadFile, removed.FileId, title, removed.DatapadId, removed.Player),
            DatapadFolderRestored restored => ItemEntry(e, restored.OccurredAtUtc, HackingLogEntryKind.ItemRestored,
                HackingTarget.DatapadFolder, restored.FolderId, restored.Name, restored.DatapadId, player: null),
            DatapadFileRestored restored => ItemEntry(e, restored.OccurredAtUtc, HackingLogEntryKind.ItemRestored,
                HackingTarget.DatapadFile, restored.FileId, restored.Title, restored.DatapadId, player: null),
            DatapadItemEncrypted encrypted => ItemEntry(e, encrypted.OccurredAtUtc, HackingLogEntryKind.ItemEncrypted,
                encrypted.Target, encrypted.ItemId, encrypted.ItemName, encrypted.DatapadId, encrypted.Player) with
            {
                OldLevel = encrypted.PreviousLevel,
                NewLevel = encrypted.Level
            },
            BreachStarted started => new HackingLogEntryDocument(e.Id, e.Sequence, started.OccurredAtUtc,
                HackingLogEntryKind.BreachStarted, HackingTarget.Network, started.NetworkId, started.NetworkName,
                CatalogNames.Normalize(started.NetworkName))
            {
                CharacterId = started.CharacterId,
                NetworkId = started.NetworkId,
                DeviceId = started.DeviceId,
                BreachId = started.BreachId,
                ChallengeId = started.ChallengeId,
                Difficulty = started.NetworkLevel
            },
            BreachEnded ended => new HackingLogEntryDocument(e.Id, e.Sequence, ended.OccurredAtUtc,
                HackingLogEntryKind.BreachEnded, HackingTarget.Network, ended.NetworkId, ended.NetworkName,
                CatalogNames.Normalize(ended.NetworkName))
            {
                ListedUnderUtc = ended.StartedAtUtc,
                CharacterId = ended.CharacterId,
                NetworkId = ended.NetworkId,
                DeviceId = ended.DeviceId,
                BreachId = ended.BreachId
            },
            BreachNodeOpened opened => new HackingLogEntryDocument(e.Id, e.Sequence, opened.OccurredAtUtc,
                HackingLogEntryKind.TargetOpened, opened.Kind.Target, opened.NodeId, opened.TargetName,
                CatalogNames.Normalize(opened.TargetName))
            {
                CharacterId = opened.CharacterId,
                NetworkId = opened.NetworkId,
                DeviceId = opened.DeviceId,
                BreachId = opened.BreachId,
                ChallengeId = opened.ChallengeId,
                Difficulty = opened.Level
            },
            BreachItemOpened opened => BreachItemEntry(e, opened.OccurredAtUtc, HackingLogEntryKind.TargetOpened, opened.Item) with
            {
                CharacterId = opened.CharacterId,
                NetworkId = opened.NetworkId,
                DeviceId = opened.DeviceId,
                BreachId = opened.BreachId,
                ChallengeId = opened.ChallengeId,
                Difficulty = opened.Item.Level
            },
            BreachItemCopied copied => BreachItemEntry(e, copied.OccurredAtUtc, HackingLogEntryKind.ItemCopied,
                copied.Item, copied.AttachmentTitle) with
            {
                CharacterId = copied.CharacterId,
                NetworkId = copied.NetworkId,
                DeviceId = copied.DeviceId,
                BreachId = copied.BreachId,
                DatapadId = copied.DatapadId
            },
            BreachStoryOpened opened => StoryEntry(e, opened.OccurredAtUtc, HackingLogEntryKind.TargetOpened, opened.StoryId,
                opened.Title, opened.NetworkId) with
            {
                CharacterId = opened.CharacterId,
                DeviceId = opened.DeviceId,
                BreachId = opened.BreachId,
                ChallengeId = opened.ChallengeId,
                Difficulty = opened.Level
            },
            BreachStoryChanged changed => StoryEntry(e, changed.OccurredAtUtc, HackingLogEntryKind.StoryChanged,
                changed.StoryId, Renamed(changed.PreviousTitle, changed.Title), changed.NetworkId) with
            {
                CharacterId = changed.CharacterId,
                DeviceId = changed.DeviceId,
                BreachId = changed.BreachId
            },
            BreachStoryPlanted planted => StoryEntry(e, planted.OccurredAtUtc, HackingLogEntryKind.StoryPlanted,
                planted.StoryId, planted.Title, planted.NetworkId) with
            {
                CharacterId = planted.CharacterId,
                DeviceId = planted.DeviceId,
                BreachId = planted.BreachId,
                ChallengeId = planted.ChallengeId,
                Difficulty = planted.Level
            },
            NewsStoryRestored restored => StoryEntry(e, restored.OccurredAtUtc, HackingLogEntryKind.StoryPutBack,
                restored.StoryId, Renamed(restored.ReplacedTitle, restored.Title), restored.NetworkId) with
            {
                AdministratorId = e.UserName
            },
            NewsStoryChecked check => StoryEntry(e, check.OccurredAtUtc,
                check.IsProvenFake ? HackingLogEntryKind.StoryFlagged : HackingLogEntryKind.StoryNotProvenFake,
                check.StoryId, check.Title, check.NetworkId) with
            {
                CharacterId = check.CharacterId,
                DeviceId = check.DeviceId,
                CharacterLevel = check.CharacterLevel
            },
            NewsStoryFlagRemoved removed => StoryEntry(e, removed.OccurredAtUtc, HackingLogEntryKind.StoryFlagRemoved,
                removed.StoryId, removed.Title, removed.NetworkId) with
            {
                AdministratorId = e.UserName
            },
            InboxProtectionLevelChanged changed => LevelEntry(e, changed.OccurredAtUtc, HackingTarget.Inbox, changed.InboxId,
                changed.TargetName, changed.NetworkId, changed.HelperCharacterId) with
            {
                OldLevel = changed.PreviousLevel,
                NewLevel = changed.Level
            },
            StorageProtectionLevelChanged changed => LevelEntry(e, changed.OccurredAtUtc, HackingTarget.Storage,
                changed.StorageId, changed.TargetName, changed.NetworkId, changed.HelperCharacterId) with
            {
                OldLevel = changed.PreviousLevel,
                NewLevel = changed.Level
            },
            BreachAlertRaised raised => new HackingLogEntryDocument(e.Id, e.Sequence, raised.OccurredAtUtc,
                HackingLogEntryKind.AlertRaised, HackingTarget.TrackedHacker, raised.AlertId, raised.HackerName,
                CatalogNames.Normalize(raised.HackerName))
            {
                CharacterId = raised.DefenderId,
                NetworkId = raised.NetworkId,
                DeviceId = raised.DeviceId,
                BreachId = raised.BreachId
            },
            HackedThingFound { Finding.Thing: var thing } found => new HackingLogEntryDocument(e.Id, e.Sequence,
                found.OccurredAtUtc, HackingLogEntryKind.HackFound, thing.Target, thing.ItemId, thing.TargetName,
                CatalogNames.Normalize(thing.TargetName))
            {
                CharacterId = found.DefenderId,
                NetworkId = found.NetworkId,
                BreachId = found.BreachId,
                ChallengeId = found.ChallengeId
            },
            HackOriginFound found => new HackingLogEntryDocument(e.Id, e.Sequence, found.OccurredAtUtc,
                HackingLogEntryKind.HackOriginFound, HackingTarget.TrackedHacker, found.AlertId, found.HackerName,
                CatalogNames.Normalize(found.HackerName))
            {
                CharacterId = found.DefenderId,
                NetworkId = found.NetworkId,
                DeviceId = found.DeviceId,
                BreachId = found.BreachId,
                ChallengeId = found.ChallengeId
            },
            _ => null
        };

    /// <summary>Both headlines, so that a search for either finds the entry.</summary>
    private static string Renamed(string previousTitle, string title) =>
        previousTitle == title ? title : $"{previousTitle} → {title}";

    private static HackingLogEntryDocument StoryEntry(IEvent e, DateTimeOffset occurredAtUtc, HackingLogEntryKind kind,
        Guid storyId, string name, Guid networkId) =>
        new(e.Id, e.Sequence, occurredAtUtc, kind, HackingTarget.NewsStory, storyId, name, CatalogNames.Normalize(name))
        {
            NetworkId = networkId
        };

    private static HackingLogEntryDocument BreachItemEntry(IEvent e, DateTimeOffset occurredAtUtc, HackingLogEntryKind kind,
        BreachedItem item, string? attachmentTitle = null)
    {
        var targetName = attachmentTitle is null ? item.TargetName : $"{attachmentTitle} · {item.TargetName}";
        return new HackingLogEntryDocument(e.Id, e.Sequence, occurredAtUtc, kind, item.Target, item.ItemId, targetName,
            CatalogNames.Normalize(targetName));
    }

    /// <param name="helperCharacterId">The character who gave the level; <see langword="null"/> when a game master did.</param>
    private static HackingLogEntryDocument LevelEntry(IEvent e, DateTimeOffset occurredAtUtc, HackingTarget target,
        Guid targetId, string targetName, Guid networkId, Guid? helperCharacterId) =>
        new(e.Id, e.Sequence, occurredAtUtc, HackingLogEntryKind.LevelGiven, target, targetId, targetName,
            CatalogNames.Normalize(targetName))
        {
            CharacterId = helperCharacterId,
            AdministratorId = helperCharacterId is null ? e.UserName : null,
            NetworkId = networkId
        };

    /// <param name="player">The player who acted; <see langword="null"/> when the event's recorded actor did.</param>
    private static HackingLogEntryDocument ItemEntry(IEvent e, DateTimeOffset occurredAtUtc, HackingLogEntryKind kind,
        HackingTarget target, Guid itemId, string itemName, Guid datapadId, DatapadPlayer? player) =>
        new(e.Id, e.Sequence, occurredAtUtc, kind, target, itemId, itemName, CatalogNames.Normalize(itemName))
        {
            CharacterId = player?.CharacterId,
            AdministratorId = player is null ? e.UserName : null,
            NetworkId = player?.NetworkId,
            DeviceId = player?.DeviceId,
            DatapadId = datapadId
        };

    private static HackingLogEntryDocument ChallengeEntry(IEvent e, DateTimeOffset occurredAtUtc, HackingLogEntryKind kind,
        HackingTarget target, Guid targetId, ChallengeFacts facts) =>
        new(e.Id, e.Sequence, occurredAtUtc, kind, target, targetId, facts.TargetName, CatalogNames.Normalize(facts.TargetName))
        {
            ListedUnderUtc = facts.StartedAtUtc ?? occurredAtUtc,
            NetworkId = facts.NetworkId,
            DeviceId = facts.DeviceId,
            DatapadId = facts.DatapadId,
            BreachId = facts.BreachId,
            Difficulty = facts.Difficulty,
            CharacterLevel = facts.CharacterLevel,
            PlugName = facts.PlugName
        };

    private static HackingLogEntryKind KindOf(ChallengeOutcome outcome) =>
        outcome switch
        {
            ChallengeOutcome.Succeeded => HackingLogEntryKind.ChallengeSucceeded,
            ChallengeOutcome.Failed => HackingLogEntryKind.ChallengeFailed,
            ChallengeOutcome.TargetChanged => HackingLogEntryKind.ChallengeTargetChanged,
            ChallengeOutcome.NothingLeft => HackingLogEntryKind.ChallengeNothingLeft,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A challenge never ends as this.")
        };
}
