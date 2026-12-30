using Marten;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NetworkEvents;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <summary>
/// The network and inbox steps of the character commands. Inbox changes are only made through a command that takes
/// the character stream for writing, so that stream's version check also guards the character's inboxes.
/// </summary>
internal static class CharacterNetworkWrites
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// Checks the newly added networks, then applies the asked inboxes; see <see cref="LockAddedNetworksAsync"/>
        /// and <see cref="ApplyInboxesAsync"/>.
        /// </summary>
        public async Task<(RosterOutcome Outcome, IReadOnlyList<Guid> ChangedInboxIds)> ApplyNetworksAsync(
            Guid characterId,
            IEnumerable<Guid> addedNetworkIds,
            CharacterDefinition definition,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            var outcome = await session.LockAddedNetworksAsync(addedNetworkIds, cancellationToken);
            return outcome == RosterOutcome.Succeeded
                ? await session.ApplyInboxesAsync(
                    characterId,
                    definition.Name.Trim(),
                    new CharacterNetworkSet(definition.NetworkIds, definition.HasDefaultNetwork),
                    definition.Inboxes,
                    now,
                    cancellationToken)
                : (outcome, []);
        }

        /// <summary>
        /// Checks that every newly added network is selectable: it exists, is enabled, and is not the default. Each
        /// one's stream is marked <c>AlwaysEnforceConsistency</c>, so a change to it before the commit fails the
        /// command.
        /// </summary>
        public async Task<RosterOutcome> LockAddedNetworksAsync(IEnumerable<Guid> addedNetworkIds,
            CancellationToken cancellationToken)
        {
            foreach (var networkId in addedNetworkIds)
            {
                var network = await session.Events.FetchForWriting<NetworkDocument>(networkId, cancellationToken);
                switch (network.Aggregate)
                {
                    case null:
                        return RosterOutcome.UnknownNetwork;
                    case { IsEnabled: false }:
                        return RosterOutcome.NetworkDisabled;
                    case { IsDefault: true }:
                        return RosterOutcome.DefaultNetworkNotSelectable;
                    default:
                        network.AlwaysEnforceConsistency = true;
                        break;
                }
            }

            return RosterOutcome.Succeeded;
        }

        /// <summary>
        /// Opens, reopens, closes, renames and protects the character's inboxes as asked, and closes every open inbox whose
        /// network the character no longer has. An inbox opening on the current default network of a character that
        /// does not store that network is also recorded on the network-default stream, so it conflicts with a
        /// concurrent Make default.
        /// </summary>
        /// <param name="characterName">The character's name after the command.</param>
        /// <param name="networks">The networks the character has after the command.</param>
        /// <returns>The outcome, and the inboxes that changed.</returns>
        public async Task<(RosterOutcome Outcome, IReadOnlyList<Guid> ChangedInboxIds)> ApplyInboxesAsync(
            Guid characterId,
            string characterName,
            CharacterNetworkSet networks,
            IReadOnlyList<InboxInput> inputs,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            var defaultStream =
                await session.Events.FetchForWriting<NetworkDefaultDocument>(NetworkDefaultDocument.StreamId,
                    cancellationToken);
            var defaultNetworkId = defaultStream.Aggregate?.NetworkId;
            var held = networks.Held(defaultNetworkId);
            if (inputs.Any(input => input.IsOpen && !held.Contains(input.NetworkId)))
            {
                return (RosterOutcome.InboxNetworkNotHeld, []);
            }

            var existing = (await session.LoadInboxesAsync([characterId], cancellationToken))
                .ToDictionary(inbox => inbox.NetworkId);
            var named = inputs.Where(input => input.IsOpen || existing.ContainsKey(input.NetworkId)).ToArray();
            if (await session.IsAnyInboxNameTakenAsync(characterId, named, cancellationToken))
            {
                return (RosterOutcome.InboxNameAlreadyUsed, []);
            }

            Guid? openedOnUnstoredDefault = null;
            var changed = new List<Guid>();
            foreach (var input in named)
            {
                var inbox = existing.GetValueOrDefault(input.NetworkId);
                var change = inbox is not null
                    ? session.ChangeInbox(inbox, input, now)
                    : session.OpenInbox(characterId, input, now);
                var protectedId = await session.ProtectInboxAsync(
                    inbox ?? Opened(change.ChangedId!.Value, characterId, input), characterName, input, now,
                    cancellationToken);
                if ((change.ChangedId ?? protectedId) is { } changedId)
                {
                    changed.Add(changedId);
                }

                if (change.Opened && input.NetworkId == defaultNetworkId && !networks.NetworkIds.Contains(input.NetworkId))
                {
                    openedOnUnstoredDefault = change.ChangedId;
                }
            }

            var listed = inputs.Select(input => input.NetworkId).ToHashSet();
            foreach (var orphan in existing.Values.Where(inbox =>
                         inbox.IsOpen && !listed.Contains(inbox.NetworkId) && !held.Contains(inbox.NetworkId)))
            {
                session.Events.Append(orphan.Id, new InboxClosed(orphan.Id, now));
                changed.Add(orphan.Id);
            }

            if (openedOnUnstoredDefault is { } inboxId && defaultNetworkId is { } defaultId)
            {
                defaultStream.AppendOne(new DefaultNetworkInboxOpened(defaultId, inboxId, now));
            }

            return (RosterOutcome.Succeeded, changed);
        }

        private InboxChange ChangeInbox(InboxDocument inbox, InboxInput input, DateTimeOffset now)
        {
            var name = InboxNames.Normalize(input.Name);
            var renamed = name != inbox.Name;
            if (renamed)
            {
                session.Events.Append(inbox.Id, new InboxRenamed(inbox.Id, name, now));
            }

            if (input.IsOpen == inbox.IsOpen)
            {
                return new InboxChange(renamed ? inbox.Id : null, Opened: false);
            }

            session.Events.Append(inbox.Id,
                input.IsOpen ? new InboxReopened(inbox.Id, now) : new InboxClosed(inbox.Id, now));
            return new InboxChange(inbox.Id, input.IsOpen);
        }

        private InboxChange OpenInbox(Guid characterId, InboxInput input, DateTimeOffset now)
        {
            var inboxId = Guid.NewGuid();
            session.Events.StartStream<InboxDocument>(inboxId,
                new InboxOpened(inboxId, characterId, input.NetworkId, InboxNames.Normalize(input.Name), now));
            return new InboxChange(inboxId, Opened: true);
        }

        /// <returns>The inbox when its level changed.</returns>
        private async Task<Guid?> ProtectInboxAsync(InboxDocument inbox, string characterName, InboxInput input,
            DateTimeOffset now, CancellationToken cancellationToken)
        {
            if (input.ProtectionLevel is not { } level || level == inbox.ProtectionLevel)
            {
                return null;
            }

            session.Events.Append(inbox.Id, await session.InboxLevelChangedAsync(
                inbox with { Name = InboxNames.Normalize(input.Name) }, characterName, level, help: null, now,
                cancellationToken));
            return inbox.Id;
        }
    }

    private static InboxDocument Opened(Guid inboxId, Guid characterId, InboxInput input)
    {
        var name = InboxNames.Normalize(input.Name);
        return new InboxDocument(inboxId, characterId, input.NetworkId, name,
            InboxDocument.NetworkNameKey(input.NetworkId, name), IsOpen: true);
    }

    extension(IQuerySession session)
    {
        public async Task<IReadOnlyList<InboxDocument>> LoadInboxesAsync(Guid[] characterIds,
            CancellationToken cancellationToken) =>
            characterIds.Length == 0
                ? []
                : await session.Query<InboxDocument>()
                    .Where(inbox => characterIds.Contains(inbox.CharacterId))
                    .ToListAsync(cancellationToken);

        /// <summary>Whether another character's inbox in the same network already has one of the given names.</summary>
        public async Task<bool> IsAnyInboxNameTakenAsync(
            Guid characterId,
            IEnumerable<InboxInput> inputs,
            CancellationToken cancellationToken)
        {
            var keys = inputs
                .Select(input => InboxDocument.NetworkNameKey(input.NetworkId, InboxNames.Normalize(input.Name)))
                .ToArray();
            return keys.Length > 0 &&
                   await session.Query<InboxDocument>().AnyAsync(
                       inbox => keys.Contains(inbox.NetworkName) && inbox.CharacterId != characterId,
                       cancellationToken);
        }
    }
}
