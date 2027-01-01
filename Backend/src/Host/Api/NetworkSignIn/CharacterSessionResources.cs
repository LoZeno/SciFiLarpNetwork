using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.HackingChallenges;
using SciFiLarpNetwork.Backend.Api.PlayerLive;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Builds the representation of a character session: who is signed in, the player live updates, the challenges every
/// hacking screen plays (SPEC-64), and a link for each feature the character may open now (WEBFORM-38).
/// </summary>
public sealed class CharacterSessionResources(
    IEnumerable<CharacterFeature> features,
    ICharacterGameFlagService characterGameFlags,
    ICharacterInboxService inboxes,
    ICharacterProductService products,
    IApplicationText text)
{
    public async Task<SirenEntity<CharacterSessionProperties>> CreateAsync(
        CharacterSession session,
        NetworkSummary network,
        string pathBase,
        CancellationToken cancellationToken)
    {
        var resources = new DeviceResources(text, pathBase);
        var inboxName = await inboxes.FindOpenInboxNameAsync(session.CharacterId, network.NetworkId, cancellationToken);
        return new SirenEntity<CharacterSessionProperties>
        {
            Class = ["character-session"],
            Properties = new CharacterSessionProperties(session.SessionId, session.Title, session.Name,
                inboxName is null ? null : InboxAddresses.Format(inboxName, network.Code), network.NetworkId,
                network.Code, session.GameDay, session.ExpiresAtUtc),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = resources.CharacterSessionPath },
                new SirenLink { Rel = [SirenRelations.Network], Href = resources.NetworkPath(network.NetworkId) },
                new SirenLink { Rel = [SirenRelations.Device], Href = resources.DevicePath },
                new SirenLink { Rel = [SirenRelations.LiveUpdates], Href = $"{pathBase}{PlayerHub.Path}" },
                new SirenLink
                {
                    Rel = [SirenRelations.HackingChallenges],
                    Href = $"{pathBase}{HackingChallengesController.Route}"
                },
                // For every character, so that one who loses the skill during a remote breach still finds it (SPEC-50).
                new SirenLink { Rel = [SirenRelations.HackingSession], Href = $"{pathBase}/api/v1/device/hacking-session" },
                .. await FeatureLinksAsync(session.CharacterId, inboxName is not null, pathBase, cancellationToken)
            ],
            Actions = [resources.EndCharacterSessionAction()]
        };
    }

    private async Task<IEnumerable<SirenLink>> FeatureLinksAsync(
        Guid characterId,
        bool hasOpenInbox,
        string pathBase,
        CancellationToken cancellationToken)
    {
        var access = new CharacterAccess(
            await characterGameFlags.GetGameFlagsAsync(characterId, cancellationToken),
            hasOpenInbox,
            await products.HasProductToCollectAsync(characterId, cancellationToken));
        return features
            .Where(feature => feature.IsOpenTo(access))
            .Select(feature => new SirenLink
            {
                Rel = [feature.Relation],
                Href = $"{pathBase}{feature.Path}",
                Title = text.GetLocalizedText(feature.TitleKey)
            });
    }
}
