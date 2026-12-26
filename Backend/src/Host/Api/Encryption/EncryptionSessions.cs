using Microsoft.AspNetCore.Http.Features;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.Encryption;

internal static class EncryptionSessions
{
    extension(HttpContext context)
    {
        /// <summary>The signed-in character as the owner of encryption requests.</summary>
        public EncryptionOwner EncryptionOwner
        {
            get
            {
                var current = context.Features.GetRequiredFeature<CurrentCharacterSession>();
                return new EncryptionOwner(current.Session.CharacterId, current.Network.NetworkId, current.Session.SessionId);
            }
        }
    }
}
