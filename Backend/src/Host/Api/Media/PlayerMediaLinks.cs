using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Media;

internal static class PlayerMediaLinks
{
    /// <summary>Where a client loads the pictures and videos named in a body, with <c>{mediaId}</c> filled in.</summary>
    public static SirenLink Content(string pathBase) =>
        new() { Rel = [SirenRelations.MediaContent], Href = $"{pathBase}/api/v1/device/media/{{mediaId}}/content" };
}
